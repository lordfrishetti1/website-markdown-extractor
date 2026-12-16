using System.Text.RegularExpressions;
using AngleSharp.Dom;
using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class BoilerplateDetectionService
{
    private const int MinimumRepeatedTextLength = 12;
    private const int MaximumRepeatedTextLength = 4000;
    private static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private static readonly HashSet<string> FurnitureTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "ad", "ads", "advert", "advertisement", "account", "breadcrumb", "breadcrumbs", "cloud",
        "cart", "category", "consent", "cookie", "footer", "header", "login", "menu",
        "navigation", "newsletter", "next", "pagination", "popup", "prev", "previous", "privacy", "recommendation",
        "recommendations", "related", "search", "share", "sidebar", "social", "subscribe",
        "tag", "tagcloud", "toolbar", "widget", "comment", "comments", "form"
    };
    private static readonly HashSet<string> FurnitureRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "banner", "complementary", "contentinfo", "dialog", "menu", "navigation", "search"
    };
    private static readonly HashSet<string> ContentTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "article", "blockquote", "dd", "dl", "dt", "h1", "h2", "h3", "h4", "h5", "h6",
        "li", "main", "ol", "p", "pre", "table", "td", "th", "tr", "ul"
    };
    private static readonly string[] InterfaceText =
    {
        "subscribe", "share this", "log in", "cookie preferences", "related posts",
        "related articles", "search this site", "previous page", "next page",
        "comment", "comments", "post a comment", "sign in", "create account",
        "shopping cart", "advertisement", "advert", "tag cloud", "all tags"
    };
    private static readonly string[] DocumentRoleText =
    {
        "author", "byline", "citation", "disclaimer", "doctrinal", "footnote",
        "historical", "masthead", "publication", "quotation", "reference", "revision", "source"
    };

    public BoilerplateDetectionResult Detect(
        WebsiteTemplateDiscoveryResult websiteTemplates,
        IReadOnlyList<HtmlDocumentLoadResult> loadedPages,
        HtmlDocumentLoadResult page,
        ErrorPageClassificationResult pageClassification,
        ContentCandidateSelectionResult? contentSelection = null,
        PageConfigurationResolution? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(websiteTemplates);
        ArgumentNullException.ThrowIfNull(loadedPages);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(pageClassification);

        var diagnostics = new List<string>();
        if (!PathComparer.Equals(page.SourceRelativePath, pageClassification.SourceRelativePath))
        {
            diagnostics.Add("Page classification source path does not match the page; automatic boilerplate decisions were withheld.");
            return Result(
                websiteTemplates,
                page.SourceRelativePath,
                templateId: null,
                peerPageCount: 0,
                decisions: Array.Empty<BoilerplateElementDecision>(),
                diagnostics,
                requiresReview: true);
        }

        if (pageClassification.IsRejected)
        {
            diagnostics.Add("Rejected error or non-content pages are not analyzed for boilerplate.");
            return Result(
                websiteTemplates,
                page.SourceRelativePath,
                templateId: null,
                peerPageCount: 0,
                decisions: Array.Empty<BoilerplateElementDecision>(),
                diagnostics,
                requiresReview: false);
        }

        var knownPagePaths = websiteTemplates.PageSummaries
            .Select(summary => summary.SourceRelativePath)
            .ToHashSet(PathComparer);
        if (!knownPagePaths.Contains(page.SourceRelativePath))
        {
            diagnostics.Add("Page is not part of this website's template-discovery result; automatic decisions were withheld.");
            return Result(
                websiteTemplates,
                page.SourceRelativePath,
                templateId: null,
                peerPageCount: 0,
                decisions: Array.Empty<BoilerplateElementDecision>(),
                diagnostics,
                requiresReview: true);
        }

        if (page.Document is null || !page.IsSuccessful || page.RequiresReview)
        {
            diagnostics.Add("Page HTML is unavailable or requires review; automatic boilerplate exclusions were withheld.");
            return Result(
                websiteTemplates,
                page.SourceRelativePath,
                templateId: null,
                peerPageCount: 0,
                decisions: Array.Empty<BoilerplateElementDecision>(),
                diagnostics,
                requiresReview: true);
        }

        var websiteScopeUncertain = websiteTemplates.Website.IsAmbiguous ||
                                    websiteTemplates.Website.IsProvisional;
        var template = websiteTemplates.Templates.FirstOrDefault(candidate =>
            candidate.PagePaths.Contains(page.SourceRelativePath, PathComparer));
        if (websiteScopeUncertain)
        {
            diagnostics.Add("Website identity is ambiguous or provisional; automatic cross-page boilerplate exclusions were withheld.");
            template = null;
        }

        var recurringTemplateTrusted = template is not null && template.SimilarityConfidence >= 0.65;
        if (template is not null && !recurringTemplateTrusted)
        {
            diagnostics.Add("Template similarity is too uncertain for automatic boilerplate exclusions.");
        }
        var pagesByPath = BuildPageMap(loadedPages, knownPagePaths, page, diagnostics);
        var templatePaths = template?.PagePaths.ToHashSet(PathComparer)
                            ?? new HashSet<string>(PathComparer) { page.SourceRelativePath };
        var peers = templatePaths
            .Where(pagesByPath.ContainsKey)
            .Select(path => pagesByPath[path])
            .Where(IsUsablePage)
            .OrderBy(peer => peer.SourceRelativePath, PathComparer)
            .ToArray();

        if (!peers.Any(peer => PathComparer.Equals(peer.SourceRelativePath, page.SourceRelativePath)))
        {
            peers = peers.Append(page)
                .OrderBy(peer => peer.SourceRelativePath, PathComparer)
                .ToArray();
        }

        if (template is null)
        {
            diagnostics.Add("No recurring template was discovered for this page; cross-page boilerplate detection is disabled.");
        }
        else if (peers.Length < template.PagePaths.Count)
        {
            diagnostics.Add(
                $"Only {peers.Length} of {template.PagePaths.Count} template pages were available; missing pages do not count as recurrence support.");
        }

        var structureSupport = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var textSupport = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var stableClasses = GetCommonTemplateTokens(template, "stable-class-token", "class:");
        var stableIds = GetCommonTemplateTokens(template, "stable-id", "id:");
        foreach (var peer in peers)
        {
            foreach (var element in GetAnalyzedElements(peer.Document!))
            {
                var structuralSignature = CreateStructuralSignature(element, stableClasses, stableIds);
                AddSupport(structureSupport, structuralSignature, peer.SourceRelativePath);

                var text = HtmlTextUtilities.GetVisibleText(element);
                if (text.Length is >= MinimumRepeatedTextLength and <= MaximumRepeatedTextLength)
                {
                    AddSupport(textSupport, text, peer.SourceRelativePath);
                }
            }
        }

        var minimumSupport = template is null
            ? int.MaxValue
            : Math.Max(2, (int)Math.Ceiling(template.PagePaths.Count * 2.0 / 3.0));
        var configuredElements = GetConfiguredExcludeElements(page.Document, configuration, diagnostics);
        var selectedRoots = contentSelection?.SelectedCandidates
            .Select(candidate => candidate.Element)
            .ToArray() ?? Array.Empty<IElement>();
        var defaults = configuration?.Defaults.Value ?? new ExtractorDefaults();
        var minimumContentLength = defaults.MinimumContentCharacters;
        var maximumLinkDensity = defaults.MaximumLinkDensity;
        var suppressAutomaticExclusions =
            pageClassification.RequiresReview ||
            pageClassification.Confidence == PageConfidenceCategory.Low ||
            page.RequiresReview ||
            configuration?.NeedsReview == true ||
            contentSelection?.NeedsReview == true ||
            websiteScopeUncertain ||
            template is not null && !recurringTemplateTrusted;
        if (suppressAutomaticExclusions)
        {
            diagnostics.Add("Page-level uncertainty prevents automatic boilerplate exclusions; configured exclusions remain explicit.");
        }

        var decisions = new List<BoilerplateElementDecision>();
        foreach (var element in GetAnalyzedElements(page.Document))
        {
            var signature = CreateStructuralSignature(element, stableClasses, stableIds);
            var structurePageCount = structureSupport.GetValueOrDefault(signature)?.Count ?? 0;
            var text = HtmlTextUtilities.GetVisibleText(element);
            var textPageCount = textSupport.GetValueOrDefault(text)?.Count ?? 0;
            var repeatedStructure = template is not null &&
                                    structurePageCount >= minimumSupport;
            var repeatedText = template is not null &&
                               text.Length is >= MinimumRepeatedTextLength and <= MaximumRepeatedTextLength &&
                               textPageCount >= minimumSupport;
            var snapshot = AnalyzeElement(
                element,
                text,
                repeatedStructure,
                repeatedText,
                minimumContentLength,
                maximumLinkDensity);
            var configuredMatch = configuredElements.Any(configuredElement =>
                ReferenceEquals(configuredElement, element));
            var overlapsSelectedContent = selectedRoots.Any(root => IsProtectedBySelectedContent(element, root));
            if (!configuredMatch &&
                !snapshot.IsPotentialCandidate &&
                !overlapsSelectedContent)
            {
                continue;
            }

            IReadOnlyList<BoilerplateEvidence> evidence =
                BuildEvidence(snapshot, structurePageCount, textPageCount, template?.PagePaths.Count ?? 1);
            if (configuredMatch)
            {
                evidence = evidence.Append(new BoilerplateEvidence(
                    "configured-exclude-selector",
                    "The element matches a resolved user-configured exclusion selector.")).ToArray();
            }

            var decision = Decide(
                snapshot,
                evidence,
                configuredMatch,
                overlapsSelectedContent,
                suppressAutomaticExclusions,
                recurringTemplateTrusted);
            decisions.Add(new BoilerplateElementDecision(
                element,
                CreateElementPath(element),
                decision.Disposition,
                decision.Confidence,
                repeatedStructure || repeatedText,
                evidence));
        }

        decisions = CollapseNestedDecisions(decisions);
        var requiresReview = suppressAutomaticExclusions ||
                             decisions.Any(decision => decision.Disposition == BoilerplateDisposition.NeedsReview);
        return Result(
            websiteTemplates,
            page.SourceRelativePath,
            template?.TemplateId,
            peers.Length,
            decisions,
            diagnostics,
            requiresReview);
    }

    private static Dictionary<string, HtmlDocumentLoadResult> BuildPageMap(
        IReadOnlyList<HtmlDocumentLoadResult> loadedPages,
        IReadOnlySet<string> knownPagePaths,
        HtmlDocumentLoadResult targetPage,
        ICollection<string> diagnostics)
    {
        var pagesByPath = new Dictionary<string, HtmlDocumentLoadResult>(PathComparer);
        var duplicatePaths = new HashSet<string>(PathComparer);
        var ignoredForeignPage = false;
        foreach (var loadedPage in loadedPages)
        {
            if (!knownPagePaths.Contains(loadedPage.SourceRelativePath))
            {
                ignoredForeignPage = true;
                continue;
            }

            if (!pagesByPath.TryAdd(loadedPage.SourceRelativePath, loadedPage))
            {
                pagesByPath.Remove(loadedPage.SourceRelativePath);
                duplicatePaths.Add(loadedPage.SourceRelativePath);
            }
        }

        foreach (var duplicatePath in duplicatePaths)
        {
            pagesByPath.Remove(duplicatePath);
            diagnostics.Add($"Duplicate loaded-page results for '{duplicatePath}' were excluded from recurrence analysis.");
        }

        if (ignoredForeignPage)
        {
            diagnostics.Add("Loaded pages outside this website's template-discovery result were ignored.");
        }

        pagesByPath[targetPage.SourceRelativePath] = targetPage;
        return pagesByPath;
    }

    private static bool IsUsablePage(HtmlDocumentLoadResult page) =>
        page.Document is not null && page.IsSuccessful && !page.RequiresReview;

    private static IReadOnlySet<string> GetCommonTemplateTokens(
        DiscoveredTemplate? template,
        string category,
        string featurePrefix) =>
        template?.Evidence
            .Where(evidence =>
                evidence.Category.Equals(category, StringComparison.Ordinal) &&
                evidence.Feature.StartsWith(featurePrefix, StringComparison.Ordinal))
            .Select(evidence => evidence.Feature[featurePrefix.Length..])
            .ToHashSet(StringComparer.OrdinalIgnoreCase)
        ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<IElement> GetAnalyzedElements(IDocument document) =>
        document.QuerySelectorAll(
                "body, header, nav, footer, aside, form, [role], [id], [class], " +
                "main, article, section, blockquote, table, td, th, tr, p, h1, h2, h3, h4, h5, h6, " +
                "ul, ol, li, dl, dt, dd, pre, div, center, font, cite")
            .Distinct();

    private static string CreateStructuralSignature(
        IElement element,
        IReadOnlySet<string> stableClasses,
        IReadOnlySet<string> stableIds)
    {
        var segments = new Stack<string>();
        var current = element;
        for (var depth = 0; current is not null && depth < 6; depth++, current = current.ParentElement)
        {
            var segment = current.TagName.ToLowerInvariant();
            var id = current.GetAttribute("id")?.Trim();
            if (!string.IsNullOrEmpty(id) && stableIds.Contains(id))
            {
                segment += $"#{id.ToLowerInvariant()}";
            }

            var classes = GetClassTokens(current)
                .Where(stableClasses.Contains)
                .OrderBy(token => token, StringComparer.OrdinalIgnoreCase)
                .Select(token => token.ToLowerInvariant())
                .ToArray();
            if (classes.Length > 0)
            {
                segment += $".{string.Join(".", classes)}";
            }

            segments.Push(segment);
        }

        return string.Join(">", segments);
    }

    private static string[] GetClassTokens(IElement element) =>
        (element.GetAttribute("class") ?? string.Empty)
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void AddSupport(
        IDictionary<string, HashSet<string>> support,
        string feature,
        string sourceRelativePath)
    {
        if (!support.TryGetValue(feature, out var pages))
        {
            pages = new HashSet<string>(PathComparer);
            support.Add(feature, pages);
        }

        pages.Add(sourceRelativePath);
    }

    private static ElementSnapshot AnalyzeElement(
        IElement element,
        string visibleText,
        bool repeatedStructure,
        bool repeatedText,
        int minimumContentLength,
        double maximumLinkDensity)
    {
        var identity = string.Join(
            " ",
            element.GetAttribute("id"),
            element.GetAttribute("class"));
        var identityTokens = Regex.Split(identity, @"[^a-zA-Z0-9]+")
            .Where(token => token.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var identityFurniture = identityTokens.Overlaps(FurnitureTokens);
        var roleTokens = (element.GetAttribute("role") ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var tag = element.TagName.ToLowerInvariant();
        var roleFurniture = roleTokens.Any(FurnitureRoles.Contains);
        var semanticFurniture = tag is "nav" or "header" or "footer" or "aside" or "form" ||
                                roleFurniture;
        var linkCount = element.QuerySelectorAll("a").Length;
        var linkTextLength = element.QuerySelectorAll("a")
            .Sum(anchor => HtmlTextUtilities.GetVisibleText(anchor).Length);
        var linkDensity = visibleText.Length == 0
            ? 0
            : Math.Min(1, linkTextLength / (double)visibleText.Length);
        var highLinkDensity = linkDensity > maximumLinkDensity && visibleText.Length >= 20;
        var hasInterfaceText = InterfaceText.Any(phrase =>
            visibleText.Contains(phrase, StringComparison.OrdinalIgnoreCase));
        var hasDocumentRoleText = DocumentRoleText.Any(phrase =>
            visibleText.Contains(phrase, StringComparison.OrdinalIgnoreCase));
        var hasGenericCopyrightText = !hasDocumentRoleText &&
                                      visibleText.Length <= 160 &&
                                      (visibleText.Contains("all rights reserved", StringComparison.OrdinalIgnoreCase) ||
                                       visibleText.Contains("copyright", StringComparison.OrdinalIgnoreCase) ||
                                       visibleText.Contains("©", StringComparison.Ordinal));
        var isContentTag = ContentTags.Contains(tag);
        var hasHeading = element.QuerySelector("h1, h2, h3") is not null ||
                         tag is "h1" or "h2" or "h3";
        var hasParagraphOrQuote = tag is "p" or "blockquote" ||
                                  element.QuerySelector("p, blockquote") is not null;
        var hasTableContent = tag is "table" or "td" or "th" or "tr" ||
                              element.QuerySelector("table, td, th, tr") is not null;
        var hasContentNeighbor = element.ParentElement?.Children.Any(sibling =>
            !ReferenceEquals(sibling, element) && IsContentLandmark(sibling)) == true;
        var hasDirectText = tag == "body" && element.ChildNodes.Any(node =>
            node.NodeType == NodeType.Text &&
            HtmlTextUtilities.NormalizeWhitespace(node.TextContent).Length > 0);
        var hasControls = element.QuerySelector("form, input, button, select, textarea") is not null ||
                          tag == "form";
        var hasSingleLinkNavigation =
            (tag == "nav" || roleTokens.Contains("navigation", StringComparer.OrdinalIgnoreCase)) &&
            linkCount == 1;
        var hasIndexLikeLinkCollection = hasHeading &&
                                         highLinkDensity &&
                                         linkCount >= 3 &&
                                         !hasControls &&
                                         !hasInterfaceText;
        var substantialProse = visibleText.Length >= minimumContentLength &&
                               linkDensity <= maximumLinkDensity &&
                               (hasParagraphOrQuote || hasHeading || hasDocumentRoleText);
        var hasPotentialSignals = identityFurniture || semanticFurniture ||
                                  highLinkDensity || hasInterfaceText;
        var isPotentialCandidate = hasPotentialSignals ||
                                   isContentTag ||
                                   hasTableContent ||
                                   hasDirectText ||
                                   repeatedText ||
                                   tag == "body";

        return new ElementSnapshot(
            tag,
            linkDensity,
            identityFurniture,
            semanticFurniture,
            highLinkDensity,
            hasInterfaceText,
            hasDocumentRoleText,
            hasGenericCopyrightText,
            hasHeading,
            hasParagraphOrQuote,
            hasTableContent,
            hasContentNeighbor,
            hasDirectText,
            hasControls,
            substantialProse,
            repeatedStructure,
            repeatedText,
            isContentTag,
            isPotentialCandidate,
            hasSingleLinkNavigation,
            hasIndexLikeLinkCollection);
    }

    private static IReadOnlyList<IElement> GetConfiguredExcludeElements(
        IDocument document,
        PageConfigurationResolution? configuration,
        ICollection<string> diagnostics)
    {
        if (configuration is null)
        {
            return Array.Empty<IElement>();
        }

        if (configuration.NeedsReview)
        {
            diagnostics.Add("Configuration resolution requires review; unresolved exclude selectors were not applied.");
            return Array.Empty<IElement>();
        }

        return configuration.Profile.ExcludeSelectors.Value
            .SelectMany(selector => document.QuerySelectorAll(selector))
            .Distinct()
            .ToArray();
    }

    private static IReadOnlyList<BoilerplateEvidence> BuildEvidence(
        ElementSnapshot snapshot,
        int structurePageCount,
        int textPageCount,
        int expectedPageCount)
    {
        var evidence = new List<BoilerplateEvidence>();
        void Add(string signal, string description)
        {
            if (!evidence.Any(item => item.Signal == signal))
            {
                evidence.Add(new BoilerplateEvidence(signal, description));
            }
        }

        if (snapshot.SemanticFurniture)
        {
            Add("semantic-furniture", $"The element is a {snapshot.TagName} or has a furniture-related ARIA role.");
        }

        if (snapshot.IdentityFurniture)
        {
            Add("interface-identity", "The element ID or class contains a known interface-material token.");
        }

        if (snapshot.HighLinkDensity)
        {
            Add("high-link-density", $"Links account for approximately {snapshot.LinkDensity:P0} of the element's visible text.");
        }

        if (snapshot.HasInterfaceText)
        {
            Add("interface-text", "Visible text contains a common interface phrase.");
        }

        if (snapshot.RepeatedStructure)
        {
            Add(
                "repeated-template-structure",
                $"The structural signature occurs on {structurePageCount} of {expectedPageCount} pages in the discovered template.");
        }

        if (snapshot.RepeatedText)
        {
            Add(
                "repeated-template-text",
                $"The same normalized visible text occurs on {textPageCount} of {expectedPageCount} pages in the discovered template.");
        }

        if (snapshot.HasDocumentRoleText)
        {
            Add("document-role-text", "Text suggests an author, citation, publication, quotation, reference, or similar document-specific role.");
        }

        if (snapshot.HasGenericCopyrightText)
        {
            Add("generic-copyright-text", "The short text resembles a generic copyright or all-rights-reserved notice.");
        }

        if (snapshot.HasHeading)
        {
            Add("heading-content", "The element contains a heading that may be part of the document.");
        }

        if (snapshot.HasParagraphOrQuote)
        {
            Add("prose-content", "The element contains paragraph or quotation markup.");
        }

        if (snapshot.HasTableContent)
        {
            Add("table-content", "The element contains table markup, which is preserved unless explicitly excluded.");
        }

        if (snapshot.HasContentNeighbor)
        {
            Add("neighboring-document-content", "A sibling is a main, article, section, or blockquote content landmark.");
        }

        if (snapshot.HasDirectText)
        {
            Add("body-direct-text", "The body contains direct text outside nested layout elements.");
        }

        if (snapshot.HasControls)
        {
            Add("interface-controls", "The element contains form controls.");
        }

        if (snapshot.HasSingleLinkNavigation)
        {
            Add("single-link-navigation", "The element is a semantic navigation container with exactly one link.");
        }

        if (snapshot.HasIndexLikeLinkCollection)
        {
            Add("index-like-link-collection", "The headed, link-heavy element may be a meaningful index; automatic exclusion is withheld.");
        }

        if (snapshot.SubstantialProse)
        {
            Add("substantial-prose", "The element contains substantial low-link-density document-like text.");
        }

        return evidence;
    }

    private static (BoilerplateDisposition Disposition, BoilerplateConfidenceCategory Confidence) Decide(
        ElementSnapshot snapshot,
        IReadOnlyList<BoilerplateEvidence> evidence,
        bool configuredMatch,
        bool overlapsSelectedContent,
        bool suppressAutomaticExclusions,
        bool hasRecurringTemplate)
    {
        if (configuredMatch)
        {
            return (BoilerplateDisposition.Exclude, BoilerplateConfidenceCategory.High);
        }

        var obviousInterfaceSignal =
            snapshot.IdentityFurniture ||
            snapshot.SemanticFurniture ||
            snapshot.HighLinkDensity ||
            snapshot.HasInterfaceText ||
            snapshot.HasControls;
        var protectedContent = !obviousInterfaceSignal &&
                               (overlapsSelectedContent ||
                                snapshot.IsContentTag ||
                                snapshot.HasTableContent ||
                                snapshot.HasDirectText ||
                                snapshot.SubstantialProse ||
                                snapshot.HasParagraphOrQuote ||
                                snapshot.HasDocumentRoleText ||
                                (snapshot.TagName is "header" or "footer") && snapshot.HasHeading);
        if (protectedContent)
        {
            return (BoilerplateDisposition.Preserve, BoilerplateConfidenceCategory.High);
        }

        var possibleFurniture = snapshot.IdentityFurniture ||
                                snapshot.SemanticFurniture ||
                                snapshot.HighLinkDensity ||
                                snapshot.HasInterfaceText ||
                                snapshot.HasControls;
        if (suppressAutomaticExclusions)
        {
            return possibleFurniture
                ? (BoilerplateDisposition.NeedsReview, BoilerplateConfidenceCategory.Low)
                : (BoilerplateDisposition.Preserve, BoilerplateConfidenceCategory.Medium);
        }

        if (snapshot.HasDocumentRoleText || snapshot.HasIndexLikeLinkCollection)
        {
            return possibleFurniture
                ? (BoilerplateDisposition.NeedsReview, BoilerplateConfidenceCategory.Low)
                : (BoilerplateDisposition.Preserve, BoilerplateConfidenceCategory.High);
        }

        var recurringFurniture =
            (snapshot.RepeatedStructure || snapshot.RepeatedText) &&
            (snapshot.IdentityFurniture ||
             snapshot.HasSingleLinkNavigation ||
             snapshot.SemanticFurniture &&
             (snapshot.HighLinkDensity ||
              snapshot.HasInterfaceText ||
              snapshot.HasGenericCopyrightText ||
              snapshot.HasControls) ||
             snapshot.HighLinkDensity && snapshot.HasInterfaceText ||
             snapshot.HasControls && snapshot.HasInterfaceText);
        if (recurringFurniture)
        {
            return (BoilerplateDisposition.Exclude, BoilerplateConfidenceCategory.High);
        }

        if (possibleFurniture)
        {
            return (BoilerplateDisposition.NeedsReview, BoilerplateConfidenceCategory.Low);
        }

        if (snapshot.RepeatedText || snapshot.RepeatedStructure)
        {
            return (BoilerplateDisposition.Preserve, BoilerplateConfidenceCategory.Medium);
        }

        return evidence.Count == 0
            ? (BoilerplateDisposition.Preserve, BoilerplateConfidenceCategory.Medium)
            : (BoilerplateDisposition.NeedsReview, BoilerplateConfidenceCategory.Low);
    }

    private static bool IsProtectedBySelectedContent(IElement element, IElement contentRoot)
    {
        if (IsSelfOrDescendant(contentRoot, element))
        {
            return true;
        }

        return IsSelfOrDescendant(element, contentRoot) &&
               !contentRoot.TagName.Equals("BODY", StringComparison.OrdinalIgnoreCase) &&
               !contentRoot.TagName.Equals("HTML", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsContentLandmark(IElement element) =>
        element.TagName.Equals("MAIN", StringComparison.OrdinalIgnoreCase) ||
        element.TagName.Equals("ARTICLE", StringComparison.OrdinalIgnoreCase) ||
        element.TagName.Equals("SECTION", StringComparison.OrdinalIgnoreCase) ||
        element.TagName.Equals("BLOCKQUOTE", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(element.GetAttribute("role")?.Trim(), "main", StringComparison.OrdinalIgnoreCase);

    private static bool IsSelfOrDescendant(IElement element, IElement ancestor)
    {
        for (var current = element; current is not null; current = current.ParentElement)
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    private static string CreateElementPath(IElement element)
    {
        var segments = new Stack<string>();
        for (var current = element; current is not null; current = current.ParentElement)
        {
            var segment = current.TagName.ToLowerInvariant();
            var id = current.GetAttribute("id")?.Trim();
            if (!string.IsNullOrEmpty(id))
            {
                segment += $"#{id}";
            }
            else
            {
                var classes = GetClassTokens(current)
                    .OrderBy(token => token, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(token => token, StringComparer.Ordinal)
                    .ToArray();
                if (classes.Length > 0)
                {
                    segment += $".{string.Join(".", classes)}";
                }
            }

            var sameTagSiblings = current.ParentElement?.Children
                .Where(sibling => sibling.TagName.Equals(current.TagName, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (sameTagSiblings is { Length: > 1 })
            {
                segment += $"[{Array.IndexOf(sameTagSiblings, current) + 1}]";
            }

            segments.Push(segment);
        }

        return string.Join("/", segments);
    }

    private static List<BoilerplateElementDecision> CollapseNestedDecisions(
        IReadOnlyList<BoilerplateElementDecision> decisions)
    {
        var excluded = decisions
            .Where(decision => decision.Disposition == BoilerplateDisposition.Exclude)
            .ToArray();
        return decisions
            .Where(decision =>
                decision.Disposition != BoilerplateDisposition.Exclude ||
                !excluded.Any(parent =>
                    !ReferenceEquals(parent.Element, decision.Element) &&
                    IsSelfOrDescendant(decision.Element, parent.Element) &&
                    parent.Confidence == BoilerplateConfidenceCategory.High))
            .OrderBy(decision => decision.ElementPath, StringComparer.Ordinal)
            .ToList();
    }

    private static BoilerplateDetectionResult Result(
        WebsiteTemplateDiscoveryResult websiteTemplates,
        string sourceRelativePath,
        string? templateId,
        int peerPageCount,
        IReadOnlyList<BoilerplateElementDecision> decisions,
        IReadOnlyList<string> diagnostics,
        bool requiresReview) =>
        new(
            websiteTemplates.Website.Name,
            sourceRelativePath,
            templateId,
            peerPageCount,
            decisions,
            diagnostics,
            requiresReview);

    private sealed record ElementSnapshot(
        string TagName,
        double LinkDensity,
        bool IdentityFurniture,
        bool SemanticFurniture,
        bool HighLinkDensity,
        bool HasInterfaceText,
        bool HasDocumentRoleText,
        bool HasGenericCopyrightText,
        bool HasHeading,
        bool HasParagraphOrQuote,
        bool HasTableContent,
        bool HasContentNeighbor,
        bool HasDirectText,
        bool HasControls,
        bool SubstantialProse,
        bool RepeatedStructure,
        bool RepeatedText,
        bool IsContentTag,
        bool IsPotentialCandidate,
        bool HasSingleLinkNavigation,
        bool HasIndexLikeLinkCollection);
}
