using System.Text.RegularExpressions;
using AngleSharp.Dom;
using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class ContentCandidateScoringService
{
    private const double MinimumSelectionScore = 52;
    private const double MinimumBodyFallbackScore = 48;
    private const double AmbiguousScoreMargin = 5;
    private static readonly HashSet<string> ContentTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "content", "article", "entry", "story", "post", "document", "sermon", "lesson", "text"
    };
    private static readonly HashSet<string> InterfaceTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "menu", "nav", "navigation", "sidebar", "header", "footer", "advert",
        "advertisement", "ads", "cookie", "consent", "social", "related",
        "recommendation", "recommendations", "tag", "tagcloud", "pagination",
        "previous", "next", "login", "account", "search"
    };
    private static readonly HashSet<string> NegativeTextTerms = new(StringComparer.OrdinalIgnoreCase)
    {
        "advertisement", "advertising", "sponsored", "cookie", "consent", "log in",
        "login", "related posts", "share this", "social media", "subscribe"
    };

    public ContentCandidateSelectionResult Select(
        IDocument document,
        PageConfigurationResolution configuration,
        DiscoveredTemplate? discoveredTemplate = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(configuration);

        if (configuration.Status == ConfigurationResolutionStatus.Ambiguous)
        {
            return ReviewResult(
                "Configuration is ambiguous; no content candidate was selected.",
                configuration.Diagnostics);
        }

        if (configuration.NeedsReview)
        {
            var diagnostics = configuration.Diagnostics.ToList();
            if (configuration.FailedContentSelectors.Count > 0)
            {
                diagnostics.Add(
                    $"Required content selectors failed: {string.Join(", ", configuration.FailedContentSelectors)}.");
            }

            diagnostics.Add("Required content match failed; heuristic fallback was not attempted.");
            return ReviewResult("Required content match failed.", diagnostics);
        }

        var selectors = GetConfiguredSelectors(configuration.Profile);
        var selectionMode = configuration.Profile.ContentSelection.Value?.Mode ?? "first-match";
        if (selectors.Count > 0 && configuration.ContentCandidates.Count > 0)
        {
            var configuredCandidates = ScoreElements(
                document,
                configuration.ContentCandidates,
                configuration,
                discoveredTemplate,
                selectors,
                configuration.MatchedContentSelectors);
            if (string.Equals(selectionMode, "first-match", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(selectionMode, "combine", StringComparison.OrdinalIgnoreCase))
            {
                return new ContentCandidateSelectionResult(
                    OrderCandidates(configuredCandidates),
                    configuredCandidates,
                    ContentCandidateSelectionSource.ConfiguredSelector,
                    1,
                    needsReview: false,
                    configuration.Diagnostics);
            }

            if (!string.Equals(selectionMode, "score", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"Unsupported content selection mode '{selectionMode}'.", nameof(configuration));
            }

            var orderedConfigured = OrderCandidates(configuredCandidates);
            var decision = ChooseCandidate(orderedConfigured);
            if (decision.Candidate is null)
            {
                return new ContentCandidateSelectionResult(
                    orderedConfigured,
                    Array.Empty<ScoredContentCandidate>(),
                    ContentCandidateSelectionSource.None,
                    0,
                    needsReview: true,
                    configuration.Diagnostics.Concat(new[] { decision.Message! }).ToArray());
            }

            var scoreModeNeedsReview = decision.Message is not null;
            return new ContentCandidateSelectionResult(
                orderedConfigured,
                scoreModeNeedsReview
                    ? Array.Empty<ScoredContentCandidate>()
                    : new[] { decision.Candidate },
                scoreModeNeedsReview ? ContentCandidateSelectionSource.None : ContentCandidateSelectionSource.ConfiguredSelector,
                scoreModeNeedsReview ? 0 : decision.Candidate.Confidence,
                scoreModeNeedsReview,
                scoreModeNeedsReview
                    ? configuration.Diagnostics.Concat(new[] { decision.Message! }).ToArray()
                    : configuration.Diagnostics);
        }

        var diagnosticsForFallback = configuration.Diagnostics.ToList();
        if (selectors.Count > 0)
        {
            diagnosticsForFallback.Add(
                $"Configured content selectors did not match: {string.Join(", ", configuration.FailedContentSelectors)}. " +
                "Evaluating discovered-template and generic candidates.");
        }

        var fallbackElements = GetFallbackElements(document);
        var fallbackCandidates = ScoreElements(
            document,
            fallbackElements,
            configuration,
            discoveredTemplate,
            selectors,
            Array.Empty<string>());
        var orderedFallback = OrderCandidates(fallbackCandidates);
        var fallbackDecision = ChooseCandidate(orderedFallback);
        if (fallbackDecision.Candidate is null)
        {
            diagnosticsForFallback.Add(fallbackDecision.Message!);
            return new ContentCandidateSelectionResult(
                orderedFallback,
                Array.Empty<ScoredContentCandidate>(),
                ContentCandidateSelectionSource.None,
                0,
                needsReview: true,
                diagnosticsForFallback);
        }

        if (fallbackDecision.Message is not null)
        {
            diagnosticsForFallback.Add(fallbackDecision.Message);
            return new ContentCandidateSelectionResult(
                orderedFallback,
                Array.Empty<ScoredContentCandidate>(),
                ContentCandidateSelectionSource.None,
                0,
                needsReview: true,
                diagnosticsForFallback);
        }

        var selected = fallbackDecision.Candidate;
        var selectionSource = HasTemplateSupport(selected)
            ? ContentCandidateSelectionSource.DiscoveredTemplate
            : ContentCandidateSelectionSource.GenericFallback;
        diagnosticsForFallback.Add(selectionSource == ContentCandidateSelectionSource.DiscoveredTemplate
            ? "Selected candidate using aggregate evidence that includes a recurring template pattern."
            : "Selected the highest-scoring generic candidate using multiple independent content signals.");

        return new ContentCandidateSelectionResult(
            orderedFallback,
            new[] { selected },
            selectionSource,
            selected.Confidence,
            needsReview: false,
            diagnosticsForFallback);
    }

    private static ContentCandidateSelectionResult ReviewResult(
        string message,
        IReadOnlyList<string> existingDiagnostics) =>
        new(
            Array.Empty<ScoredContentCandidate>(),
            Array.Empty<ScoredContentCandidate>(),
            ContentCandidateSelectionSource.None,
            0,
            needsReview: true,
            existingDiagnostics.Append(message).ToArray());

    private static IReadOnlyList<string> GetConfiguredSelectors(ResolvedExtractionProfile profile)
    {
        var selectionSelectors = profile.ContentSelection.Value?.Selectors;
        return selectionSelectors is { Count: > 0 }
            ? selectionSelectors
            : profile.ContentSelectors.Value;
    }

    private static IReadOnlyList<IElement> GetFallbackElements(IDocument document) =>
        document.QuerySelectorAll(
                "body, main, article, [role~='main'], [id], [class], section, div, table, td, blockquote, " +
                "ul, ol, li, p, h1, nav, header, footer, aside, form")
            .Where(element => !IsHiddenByAncestor(element))
            .Distinct()
            .ToArray();

    private static bool IsHiddenByAncestor(IElement element)
    {
        for (var current = element; current is not null; current = current.ParentElement)
        {
            if (HtmlTextUtilities.IsExplicitlyHidden(current))
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<ScoredContentCandidate> ScoreElements(
        IDocument document,
        IEnumerable<IElement> elements,
        PageConfigurationResolution configuration,
        DiscoveredTemplate? discoveredTemplate,
        IReadOnlyList<string> configuredSelectors,
        IReadOnlyList<string> matchedSelectors)
    {
        var excludedElements = configuration.Profile.ExcludeSelectors.Value
            .SelectMany(selector => document.QuerySelectorAll(selector))
            .ToHashSet();
        return elements
            .Distinct()
            .Where(element => !IsHiddenByAncestor(element))
            .Select(element => ScoreElement(
                document,
                element,
                configuration,
                discoveredTemplate,
                configuredSelectors,
                matchedSelectors,
                excludedElements))
            .ToArray();
    }

    private static ScoredContentCandidate ScoreElement(
        IDocument document,
        IElement element,
        PageConfigurationResolution configuration,
        DiscoveredTemplate? discoveredTemplate,
        IReadOnlyList<string> configuredSelectors,
        IReadOnlyList<string> matchedSelectors,
        IReadOnlySet<IElement> excludedElements)
    {
        var signals = new List<ContentCandidateSignal>();
        var categories = new HashSet<string>(StringComparer.Ordinal);
        var score = 0d;
        var text = HtmlTextUtilities.GetVisibleText(element);
        var textLength = text.Length;
        var visibleAnchors = element.QuerySelectorAll("a")
            .Where(anchor => !IsHiddenByAncestor(anchor))
            .ToArray();
        var linkTextLength = visibleAnchors.Sum(anchor =>
            HtmlTextUtilities.NormalizeWhitespace(anchor.TextContent).Length);
        var linkDensity = textLength == 0 ? 1 : Math.Min(1, linkTextLength / (double)textLength);
        var defaults = configuration.Defaults.Value;
        var meaningfulParagraphs = element.QuerySelectorAll("p")
            .Count(paragraph => HtmlTextUtilities.GetVisibleText(paragraph).Length >= 40);
        var headings = element.QuerySelectorAll("h1, h2, h3, h4, h5, h6");
        var hasHeading = headings.Length > 0;
        var listItemCount = element.QuerySelectorAll("ul li, ol li")
            .Count(item => HtmlTextUtilities.GetVisibleText(item).Length >= 15);
        var hasSubstantiveTable = element.QuerySelectorAll("table")
            .Any(table =>
                table.QuerySelectorAll("tr").Length >= 2 &&
                table.QuerySelectorAll("th, td").Count(cell => HtmlTextUtilities.GetVisibleText(cell).Length > 0) >= 3);
        var tokens = GetIdentityTokens(element);
        var templateFeatures = GetMatchingTemplateFeatures(element, discoveredTemplate);
        var titleProximity = IsNearConfiguredTitle(element, document, configuration.Profile.TitleSelectors.Value);

        void Add(string name, string description, double impact, string? category = null)
        {
            score += impact;
            signals.Add(new ContentCandidateSignal(name, description, impact));
            if (impact > 0 && category is not null)
            {
                categories.Add(category);
            }
        }

        var tag = element.TagName.ToLowerInvariant();
        var roleTokens = GetRoleTokens(element);
        var hasMainRole = roleTokens.Contains("main", StringComparer.OrdinalIgnoreCase);
        if (tag == "main")
        {
            Add("main-landmark", "Candidate is a MAIN element.", 16, "landmark");
        }

        if (tag == "article")
        {
            Add("article-landmark", "Candidate is an ARTICLE element.", 16, "landmark");
        }

        if (hasMainRole)
        {
            Add("main-role", "Candidate has role=main.", 14, "landmark");
        }

        if (hasHeading && textLength >= Math.Min(120, Math.Max(60, defaults.MinimumContentCharacters / 2)))
        {
            Add("heading-with-text", "Candidate has a heading followed by readable text.", 7, "document-structure");
        }
        else if (hasHeading)
        {
            Add("heading", "Candidate contains a heading.", 2, "document-structure");
        }

        if (meaningfulParagraphs >= 2)
        {
            Add("multiple-paragraphs", "Candidate contains multiple meaningful paragraphs.", 12, "document-structure");
        }
        else if (meaningfulParagraphs == 1)
        {
            Add("meaningful-paragraph", "Candidate contains a meaningful paragraph.", 5, "document-structure");
        }

        if (listItemCount >= 2)
        {
            Add("meaningful-list", "Candidate contains a list with multiple meaningful items.", 4, "document-structure");
        }

        if (element.QuerySelector("blockquote") is not null)
        {
            Add("blockquote", "Candidate contains a block quotation.", 3, "document-structure");
        }

        if (hasSubstantiveTable)
        {
            Add("substantive-table", "Candidate contains a multi-row table with substantive cells.", 4, "document-structure");
        }

        var substantiveTextBlocks = element.QuerySelectorAll("p, td, th, blockquote")
            .Count(block =>
                HtmlTextUtilities.GetVisibleText(block).Length >= 40);
        if (substantiveTextBlocks >= 2)
        {
            Add("multiple-text-blocks", "Candidate contains multiple substantial prose or table-text blocks.", 9, "text-block-density");
        }
        else if (substantiveTextBlocks == 1)
        {
            Add("substantial-text-block", "Candidate contains a substantial prose or table-text block.", 6, "text-block-density");
        }

        if (tag is "body" or "div" or "table" or "td")
        {
            var markupLength = Math.Max(1, element.OuterHtml.Length);
            var textDensity = textLength / (double)markupLength;
            if (textLength >= 120 && textDensity >= 0.25)
            {
                Add("structural-text-density",
                    "Candidate combines substantial text with a strong text-to-markup density.",
                    10,
                    "text-block-density");
            }
        }

        if (tag == "body" &&
            textLength >= Math.Max(120, defaults.MinimumContentCharacters / 2) &&
            linkDensity <= defaults.MaximumLinkDensity &&
            substantiveTextBlocks >= 1)
        {
            Add("historical-prose-body",
                "Candidate is a low-link-density BODY containing substantial historical prose blocks.",
                12,
                "text-block-density");
        }

        if (tag == "p" && textLength >= 40)
        {
            Add("direct-prose-block",
                "Candidate is a substantial direct prose paragraph.",
                7,
                "text-block-density");
        }

        if (element.QuerySelector("sup, cite, figcaption, [role='doc-footnote']") is not null)
        {
            Add("references-or-captions", "Candidate contains citation, footnote, or caption structure.", 2, "document-structure");
        }

        if (textLength >= defaults.MinimumContentCharacters)
        {
            Add("readable-text-length", $"Candidate has at least {defaults.MinimumContentCharacters} readable characters.", 14, "readable-prose");
        }
        else if (textLength >= Math.Max(80, defaults.MinimumContentCharacters / 2))
        {
            Add("readable-text-length", "Candidate has a moderate amount of readable text.", 7, "readable-prose");
        }
        else if (textLength < 40)
        {
            Add("little-readable-text", "Candidate contains very little readable text.", -14);
        }

        if (linkDensity > defaults.MaximumLinkDensity)
        {
            Add("high-link-density", $"Candidate link density {linkDensity:F2} exceeds the configured maximum.", -18);
        }
        else if (linkDensity <= Math.Min(0.20, defaults.MaximumLinkDensity))
        {
            Add("low-link-density", "Candidate has low link density.", 7, "readable-prose");
        }
        else
        {
            Add("moderate-link-density", "Candidate has moderate link density.", 3, "readable-prose");
        }

        var sentenceCount = Regex.Matches(text, @"[.!?](?:\s|$)", RegexOptions.CultureInvariant).Count;
        if (textLength >= 120 && sentenceCount >= 2)
        {
            Add("sentence-density", "Candidate contains multiple sentence-like passages.", 4, "readable-prose");
        }

        var contentIdentity = tokens.FirstOrDefault(ContentTokens.Contains);
        if (contentIdentity is not null)
        {
            Add("content-like-identity", $"ID or class token '{contentIdentity}' suggests document content.", 8, "content-identity");
        }

        var interfaceIdentity = tokens.FirstOrDefault(InterfaceTokens.Contains);
        if (interfaceIdentity is not null)
        {
            Add("interface-like-identity", $"ID or class token '{interfaceIdentity}' suggests website interface.", -13);
        }

        if (tag is "nav" or "header" or "footer" or "aside")
        {
            Add("chrome-element", $"Candidate is a {tag.ToUpperInvariant()} chrome element.", -11);
        }

        var formCount = element.QuerySelectorAll("form").Length + (tag == "form" ? 1 : 0);
        if (formCount > 0)
        {
            Add("form-controls", "Candidate contains a form or search/account controls.", -13);
        }

        var interactiveControlCount = element.QuerySelectorAll("input, textarea, select, button").Length;
        if (interactiveControlCount >= 4)
        {
            Add("many-controls", "Candidate contains many interactive controls.", -7);
        }

        var hiddenInteractiveCount = element.QuerySelectorAll("input, textarea, select, button")
            .Count(control =>
                IsHiddenByAncestor(control) ||
                string.Equals(control.GetAttribute("type"), "hidden", StringComparison.OrdinalIgnoreCase));
        if (hiddenInteractiveCount > 0)
        {
            Add("hidden-controls", "Candidate contains hidden interactive controls.", -6);
        }

        if (HasSearchControls(element))
        {
            Add("search-controls", "Candidate contains search controls.", -7);
        }

        if (visibleAnchors.Length >= 5 &&
            visibleAnchors.Average(anchor => HtmlTextUtilities.NormalizeWhitespace(anchor.TextContent).Length) <= 20)
        {
            Add("many-short-links", "Candidate contains many repeated short links.", -8);
        }

        var negativeTextTerm = NegativeTextTerms.FirstOrDefault(term =>
            text.Contains(term, StringComparison.OrdinalIgnoreCase));
        if (negativeTextTerm is not null)
        {
            Add("interface-language", $"Candidate contains interface-like term '{negativeTextTerm}'.", -4);
        }

        if (IsInsideConfiguredExclusion(element, excludedElements))
        {
            Add("configured-exclusion", "Candidate is inside an explicitly excluded region.", -25);
        }

        if (titleProximity)
        {
            Add("title-proximity", "Candidate contains a configured title selector or an H1.", 5, "document-context");
        }

        if (HasAuthorOrDateMetadata(element))
        {
            Add("author-date-metadata", "Candidate contains author or publication-date metadata.", 4, "document-context");
        }

        if (IsStructuredArticleCandidate(document, element))
        {
            Add("structured-article-metadata", "Page contains structured article metadata associated with this candidate.", 4, "document-context");
        }

        if (templateFeatures.Length > 0)
        {
            Add(
                "recurring-template-pattern",
                $"Candidate matches recurring template evidence: {string.Join(", ", templateFeatures)}.",
                9,
                "template-pattern");
        }

        var selector = FindMatchingSelector(element, document, matchedSelectors.Count > 0 ? matchedSelectors : configuredSelectors);
        var elementPath = CreateElementPath(element);
        var normalizedScore = Math.Clamp(score, 0, 100);
        return new ScoredContentCandidate(
            element,
            elementPath,
            selector,
            normalizedScore,
            normalizedScore / 100,
            categories.Order(StringComparer.Ordinal).ToArray(),
            signals);
    }

    private static string[] GetIdentityTokens(IElement element)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var current = element; current is not null; current = current.ParentElement)
        {
            AddTokens(current.GetAttribute("id"), tokens);
            AddTokens(current.GetAttribute("class"), tokens);
        }

        return tokens.Order(StringComparer.OrdinalIgnoreCase)
            .ThenBy(token => token, StringComparer.Ordinal)
            .ToArray();
    }

    private static void AddTokens(string? value, ISet<string> tokens)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        foreach (var token in Regex.Split(value, @"[^a-zA-Z0-9]+")
                     .Where(token => token.Length > 0))
        {
            tokens.Add(token);
        }
    }

    private static string[] GetRoleTokens(IElement element) =>
        (element.GetAttribute("role") ?? string.Empty)
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static string[] GetMatchingTemplateFeatures(
        IElement element,
        DiscoveredTemplate? template)
    {
        if (template is null)
        {
            return Array.Empty<string>();
        }

        var tag = element.TagName.ToLowerInvariant();
        var identities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var classTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var current = element; current is not null; current = current.ParentElement)
        {
            var id = current.GetAttribute("id")?.Trim();
            if (!string.IsNullOrEmpty(id))
            {
                ids.Add(id);
                AddTokens(id, identities);
            }

            AddTokens(current.GetAttribute("class"), identities);
            foreach (var token in (current.GetAttribute("class") ?? string.Empty)
                         .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                classTokens.Add(token);
            }
        }

        var roles = GetRoleTokens(element);
        var path = CreateElementPath(element);
        return template.Evidence
            .Where(evidence =>
            {
                if (evidence.Feature == "semantic:main")
                {
                    return tag == "main";
                }

                if (evidence.Feature == "semantic:article")
                {
                    return tag == "article";
                }

                if (evidence.Feature == "semantic:role-main")
                {
                    return roles.Contains("main", StringComparer.OrdinalIgnoreCase);
                }

                if (evidence.Feature.StartsWith("class:", StringComparison.Ordinal))
                {
                    return classTokens.Contains(evidence.Feature["class:".Length..]);
                }

                if (evidence.Feature.StartsWith("id:", StringComparison.Ordinal))
                {
                    return ids.Contains(evidence.Feature["id:".Length..]);
                }

                if (evidence.Feature.StartsWith("role:", StringComparison.Ordinal))
                {
                    return roles.Contains(evidence.Feature["role:".Length..], StringComparer.OrdinalIgnoreCase);
                }

                return evidence.Feature.StartsWith("path:", StringComparison.Ordinal) &&
                       string.Equals(evidence.Feature["path:".Length..], path, StringComparison.Ordinal);
            })
            .Select(evidence => evidence.Feature)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    private static bool IsNearConfiguredTitle(
        IElement candidate,
        IDocument document,
        IReadOnlyList<string> titleSelectors)
    {
        if (candidate.QuerySelector("h1") is not null)
        {
            return true;
        }

        foreach (var selector in titleSelectors)
        {
            if (document.QuerySelectorAll(selector).Any(candidate.Contains))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasAuthorOrDateMetadata(IElement candidate) =>
        candidate.QuerySelector(
            "[rel~='author'], [itemprop='author'], [itemprop='datePublished'], time[datetime], .author, .date, .published") is not null;

    private static bool HasSearchControls(IElement element) =>
        element.QuerySelector("[role='search']") is not null ||
        element.QuerySelectorAll("input").Any(input =>
            string.Equals(input.GetAttribute("type"), "search", StringComparison.OrdinalIgnoreCase) ||
            (input.GetAttribute("name") ?? string.Empty).Contains("search", StringComparison.OrdinalIgnoreCase) ||
            (input.GetAttribute("placeholder") ?? string.Empty).Contains("search", StringComparison.OrdinalIgnoreCase));

    private static bool IsStructuredArticleCandidate(IDocument document, IElement candidate)
    {
        if (candidate.TagName is not ("MAIN" or "ARTICLE") &&
            !GetRoleTokens(candidate).Contains("main", StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        if (document.QuerySelector("meta[property='og:type'][content='article'], [itemtype*='Article']") is not null)
        {
            return true;
        }

        return document.QuerySelectorAll("script[type='application/ld+json']")
            .Any(script => script.TextContent.Contains("Article", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsInsideConfiguredExclusion(IElement element, IReadOnlySet<IElement> exclusions)
    {
        for (var current = element; current is not null; current = current.ParentElement)
        {
            if (exclusions.Contains(current))
            {
                return true;
            }
        }

        return false;
    }

    private static string? FindMatchingSelector(
        IElement element,
        IDocument document,
        IEnumerable<string> selectors) =>
        selectors.FirstOrDefault(selector =>
            document.QuerySelectorAll(selector).Any(match => ReferenceEquals(match, element)));

    private static string CreateElementPath(IElement element)
    {
        var segments = new Stack<string>();
        var depth = 0;
        for (var current = element; current is not null && depth < 6; current = current.ParentElement, depth++)
        {
            var segment = current.TagName.ToLowerInvariant();
            var id = current.GetAttribute("id")?.Trim();
            if (!string.IsNullOrEmpty(id))
            {
                segment += $"#{id}";
            }

            var classes = (current.GetAttribute("class") ?? string.Empty)
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ThenBy(token => token, StringComparer.Ordinal)
                .Take(3)
                .ToArray();
            if (classes.Length > 0)
            {
                segment += $".{string.Join(".", classes)}";
            }

            var role = current.GetAttribute("role")?.Trim();
            if (!string.IsNullOrEmpty(role))
            {
                segment += $"[role={role.ToLowerInvariant()}]";
            }

            segments.Push(segment);
        }

        return string.Join(">", segments);
    }

    private static IReadOnlyList<ScoredContentCandidate> OrderCandidates(
        IEnumerable<ScoredContentCandidate> candidates) =>
        candidates.OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.ElementPath, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Element.TagName, StringComparer.Ordinal)
            .ToArray();

    private static CandidateDecision ChooseCandidate(IReadOnlyList<ScoredContentCandidate> candidates)
    {
        var qualified = candidates
            .Where(candidate => candidate.Score >= MinimumSelectionScore &&
                                candidate.PositiveEvidenceCategories.Count >= 2)
            .ToArray();
        var body = candidates.FirstOrDefault(candidate =>
            candidate.Element.TagName.Equals("BODY", StringComparison.OrdinalIgnoreCase));
        if (body is not null &&
            body.Score >= MinimumBodyFallbackScore &&
            body.PositiveEvidenceCategories.Count >= 3 &&
            !qualified.Any(candidate => !ReferenceEquals(candidate.Element, body.Element)))
        {
            return new CandidateDecision(body, null);
        }

        if (qualified.Length == 0)
        {
            return new CandidateDecision(
                null,
                "No candidate met the minimum aggregate score and evidence-diversity thresholds; review is required.");
        }

        var winner = qualified[0];
        if (winner.Element.TagName.Equals("BODY", StringComparison.OrdinalIgnoreCase))
        {
            var nestedWinner = qualified
                .Skip(1)
                .FirstOrDefault(candidate =>
                    winner.Element.Contains(candidate.Element) &&
                    candidate.Element.TagName is not ("P" or "TD" or "TABLE") &&
                    candidate.Score >= 48 &&
                    candidate.PositiveEvidenceCategories.Count >= 2);
            if (nestedWinner is not null)
            {
                winner = nestedWinner;
            }
        }
        var unrelatedCompetitor = qualified.Skip(1).FirstOrDefault(candidate =>
            Math.Abs(winner.Score - candidate.Score) < AmbiguousScoreMargin &&
            !winner.Element.Contains(candidate.Element) &&
            !candidate.Element.Contains(winner.Element));
        if (unrelatedCompetitor is not null)
        {
            return new CandidateDecision(
                null,
                $"Top candidates '{winner.ElementPath}' and '{unrelatedCompetitor.ElementPath}' have similar scores; review is required.");
        }

        return new CandidateDecision(winner, null);
    }

    private static bool HasTemplateSupport(ScoredContentCandidate candidate) =>
        candidate.Evidence.Any(signal => signal.Name == "recurring-template-pattern");

    private sealed record CandidateDecision(ScoredContentCandidate? Candidate, string? Message);
}
