using System.Text.RegularExpressions;
using AngleSharp.Dom;
using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class ErrorPageClassifier
{
    private static readonly string[] ErrorPhrases =
    {
        "page not found",
        "not found",
        "access denied",
        "access forbidden",
        "forbidden",
        "unavailable",
        "not available",
        "could not be found",
        "404",
        "403",
        "500",
        "internal server error",
        "server error",
        "http error",
        "bad gateway",
        "service unavailable"
    };

    private static readonly string[] PlaceholderPhrases =
    {
        "coming soon",
        "under construction",
        "under maintenance",
        "please check back",
        "default web site page",
        "domain for sale",
        "domain has expired",
        "placeholder page",
        "temporarily unavailable",
        "maintenance mode",
        "scheduled maintenance",
        "site is offline",
        "account suspended"
    };

    private static readonly string[] ServerErrorPhrases =
    {
        "the page cannot be found",
        "page cannot be found",
        "http error 404",
        "http error 403",
        "http error 500",
        "internet information services",
        "default web site page",
        "the requested url was not found on this server",
        "forbidden you don't have permission",
        "the server encountered an internal error",
        "nginx",
        "apache",
        "bad request",
        "bad gateway",
        "gateway timeout",
        "service unavailable"
    };

    private static readonly string[] InterstitialPhrases =
    {
        "checking your browser",
        "verify you are human",
        "security check",
        "enable javascript to continue",
        "captcha"
    };

    private static readonly string[] DownloaderFailurePhrases =
    {
        "failed to download",
        "download failed",
        "error downloading",
        "unable to fetch",
        "connection timed out",
        "could not retrieve this page",
        "error retrieving webpage"
    };

    private static readonly HashSet<string> ErrorTemplateTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "error", "notfound", "forbidden", "denied", "failure", "unavailable"
    };

    public ErrorPageClassificationResult Classify(
        string sourceRelativePath,
        IDocument? document,
        ExtractorConfiguration configuration,
        ContentCandidateSelectionResult? contentSelection = null,
        IReadOnlyList<HtmlDecodingDiagnostic>? loadingDiagnostics = null,
        DiscoveredTemplate? discoveredTemplate = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRelativePath);
        ArgumentNullException.ThrowIfNull(configuration);

        var defaults = configuration.Defaults
            ?? throw new InvalidOperationException("Configuration defaults must not be null.");
        var action = defaults.LowConfidenceAction;
        var evidence = new List<PageClassificationEvidence>();
        var diagnostics = (loadingDiagnostics ?? Array.Empty<HtmlDecodingDiagnostic>())
            .Select(diagnostic => diagnostic.Message)
            .Concat(contentSelection?.Diagnostics ?? Array.Empty<string>())
            .ToList();

        if (document is null)
        {
            AddEvidence(evidence, "load", "missing-document", "No parsed HTML document is available for classification.");
            diagnostics.Add("Page content could not be inspected; classification requires review.");
            return CreateLowConfidenceResult(
                sourceRelativePath,
                PageClassificationKind.Unknown,
                evidence,
                diagnostics,
                action,
                forceReview: true);
        }

        var title = HtmlTextUtilities.NormalizeWhitespace(document.QuerySelector("title")?.TextContent ?? string.Empty);
        var headings = document.QuerySelectorAll("h1, h2, h3").Select(heading =>
            HtmlTextUtilities.GetVisibleText(heading)).Where(text => text.Length > 0).ToArray();
        var headingText = string.Join(" ", headings);
        var body = document.QuerySelector("body") ?? document.DocumentElement;
        var visibleText = HtmlTextUtilities.GetVisibleText(body);
        var metadataText = GetMetadataText(document);
        var allText = string.Join(" ", new[] { title, headingText, metadataText, visibleText }
            .Where(text => text.Length > 0));
        var minimumContentLength = defaults.MinimumContentCharacters;
        var hasTitle = title.Length > 0 || headings.Length > 0 ||
                       document.QuerySelector("meta[property='og:title'], meta[name='title']") is not null;
        var linkTextLength = document.QuerySelectorAll("a")
            .Where(anchor => !IsHiddenByAncestor(anchor))
            .Sum(anchor => HtmlTextUtilities.NormalizeWhitespace(anchor.TextContent).Length);
        var linkDensity = visibleText.Length == 0
            ? 0
            : Math.Min(1, linkTextLength / (double)visibleText.Length);
        var chromeElements = document.QuerySelectorAll("header, nav, footer, aside")
            .Where(element => !HasChromeAncestor(element))
            .ToArray();
        var chromeTextLength = chromeElements.Sum(element => HtmlTextUtilities.GetVisibleText(element).Length);
        var chromeRatio = visibleText.Length == 0
            ? 0
            : Math.Min(1, chromeTextLength / (double)visibleText.Length);
        var selectedContentLength = GetSelectedContentLength(contentSelection);
        var hasSelectedContent = contentSelection is { NeedsReview: false, SelectedCandidates.Count: > 0 };
        var hasSubstantialSelectedContent = hasSelectedContent &&
            selectedContentLength >= minimumContentLength &&
            contentSelection!.SelectedCandidates.Any(candidate =>
                candidate.PositiveEvidenceCategories.Count >= 2 &&
                candidate.Confidence >= 0.52);
        var hasStrongContent = hasSubstantialSelectedContent ||
            hasSelectedContent &&
            contentSelection!.Source == ContentCandidateSelectionSource.ConfiguredSelector &&
            selectedContentLength >= Math.Max(80, minimumContentLength / 2);
        var contentIsWeak = !hasStrongContent &&
            (visibleText.Length < minimumContentLength ||
             linkDensity > defaults.MaximumLinkDensity ||
             contentSelection is { NeedsReview: true });

        AddLoadingEvidence(loadingDiagnostics, evidence);
        if (visibleText.Length == 0)
        {
            AddEvidence(evidence, "content", "empty-visible-text", "The page contains no visible text.");
        }
        else
        {
            AddEvidence(evidence, "content", "visible-text-length", $"Visible text contains {visibleText.Length} characters.");
        }

        if (hasTitle)
        {
            AddEvidence(evidence, "document", "title-or-heading", "A title, H1-H3 heading, or title metadata is present.");
        }

        if (chromeRatio >= 0.75)
        {
            AddEvidence(evidence, "layout", "chrome-dominates", $"Header, navigation, footer, and sidebar text account for approximately {chromeRatio:P0} of visible text.");
        }

        if (linkDensity > defaults.MaximumLinkDensity)
        {
            AddEvidence(evidence, "layout", "high-link-density", $"Visible link density {linkDensity:F2} exceeds the configured maximum {defaults.MaximumLinkDensity:F2}.");
        }

        if (hasSelectedContent)
        {
            AddEvidence(
                evidence,
                "content",
                "candidate-selected",
                $"Content candidate selection used {contentSelection!.Source} with {selectedContentLength} readable characters.");
        }
        else if (contentSelection is not null)
        {
            AddEvidence(evidence, "content", "no-candidate-selected", "No content candidate was selected.");
        }

        var titleError = ContainsAny(title, ErrorPhrases);
        var headingError = ContainsAny(headingText, ErrorPhrases);
        var metadataError = HasErrorStatusMetadata(document);
        var bodyError = ContainsAny(visibleText, ErrorPhrases);
        var serverSignature = ContainsAny(allText, ServerErrorPhrases);
        var configuredTitleMatch = MatchesConfiguredPattern(title, configuration.ErrorPagePatterns);
        var configuredHeadingMatch = MatchesConfiguredPattern(headingText, configuration.ErrorPagePatterns);
        var configuredMetadataMatch = MatchesConfiguredPattern(metadataText, configuration.ErrorPagePatterns);
        var configuredBodyMatch = MatchesConfiguredPattern(visibleText, configuration.ErrorPagePatterns);
        var configuredPatternMatch = configuredTitleMatch || configuredHeadingMatch ||
                                     configuredMetadataMatch || configuredBodyMatch;
        var errorSelector = HasKnownErrorSelector(document);
        var downloaderFailure = ContainsAny(visibleText, DownloaderFailurePhrases);
        var placeholder = ContainsAny(allText, PlaceholderPhrases);
        var interstitial = ContainsAny(allText, InterstitialPhrases);
        var refresh = HasMetaRefresh(document);
        var canonical = HasCanonicalMetadata(document);
        var knownErrorTemplate = HasKnownErrorTemplate(discoveredTemplate);
        var hasFrame = document.QuerySelector("frameset, frame, iframe") is not null;

        if (titleError)
        {
            AddEvidence(evidence, "error-text", "error-in-title", "The document title contains error terminology.");
        }

        if (headingError)
        {
            AddEvidence(evidence, "error-text", "error-in-heading", "A primary heading contains error terminology.");
        }

        if (metadataError)
        {
            AddEvidence(evidence, "metadata", "error-status-metadata", "Metadata explicitly contains an HTTP error status.");
        }

        if (bodyError)
        {
            AddEvidence(evidence, "error-text", "error-terminology-in-body", "Visible body text contains error terminology; this signal alone never rejects a page.");
        }

        if (serverSignature)
        {
            AddEvidence(evidence, "server-signature", "known-server-error-signature", "Visible text or metadata contains an IIS, Apache, Nginx, or server-generated error signature.");
        }

        if (configuredPatternMatch)
        {
            AddEvidence(
                evidence,
                "configuration",
                "configured-error-pattern",
                "A configured error-page text pattern matched; a pattern match alone never rejects a page.");
        }

        if (errorSelector)
        {
            AddEvidence(evidence, "structure", "known-error-selector", "An element has a known error-page ID, class, or data-error marker.");
        }

        if (knownErrorTemplate)
        {
            AddEvidence(evidence, "template", "known-error-template-pattern", "Discovered template evidence contains a stable error-page marker.");
        }

        if (downloaderFailure)
        {
            AddEvidence(evidence, "failure-notice", "downloader-failure", "Visible text matches a downloader or retrieval failure notice.");
        }

        if (placeholder)
        {
            AddEvidence(evidence, "placeholder", "placeholder-text", "Visible text matches a common placeholder or maintenance notice.");
        }

        if (interstitial)
        {
            AddEvidence(evidence, "interstitial", "interstitial-text", "Visible text resembles a browser, security, or verification interstitial.");
        }

        if (refresh)
        {
            AddEvidence(evidence, "navigation", "meta-refresh", "The document contains a META refresh navigation element.");
        }

        if (canonical)
        {
            AddEvidence(evidence, "metadata", "canonical-metadata", "Canonical URL metadata is present; canonical metadata alone is not treated as a redirect.");
        }

        if (hasFrame)
        {
            AddEvidence(evidence, "structure", "frame-element", "The page contains a FRAMESET, FRAME, or IFRAME element.");
        }

        var empty = visibleText.Length == 0 && !hasSelectedContent;
        var redirectOnly = refresh && contentIsWeak && !hasSelectedContent;
        var chromeOnly = chromeRatio >= 0.75 &&
                         (visibleText.Length < minimumContentLength || linkDensity > defaults.MaximumLinkDensity) &&
                         !hasSelectedContent;
        var blankFrame = hasFrame && visibleText.Length < Math.Min(80, minimumContentLength) && !hasSelectedContent;
        var errorTextContext = titleError || headingError;
        var errorEvidenceCount = new[]
        {
            errorTextContext,
            bodyError,
            metadataError,
            errorSelector,
            configuredPatternMatch,
            downloaderFailure,
            knownErrorTemplate,
            serverSignature
        }.Count(isPresent => isPresent);
        var clearErrorPage = contentIsWeak &&
            (errorSelector && (errorTextContext || bodyError || metadataError || configuredPatternMatch || serverSignature) ||
             configuredPatternMatch ||
             metadataError && (errorTextContext || bodyError) ||
             downloaderFailure ||
             serverSignature ||
             knownErrorTemplate && (errorTextContext || bodyError || metadataError));
        var uncertainErrorClassification = !hasStrongContent &&
            !empty &&
            !redirectOnly &&
            !chromeOnly &&
            !placeholder &&
            !downloaderFailure &&
            (errorEvidenceCount > 0 || interstitial || blankFrame);

        if (redirectOnly)
        {
            return Rejected(
                sourceRelativePath,
                PageClassificationKind.RedirectOnly,
                "A META refresh is present without substantial readable content.",
                evidence,
                diagnostics,
                action);
        }

        if (blankFrame)
        {
            return Rejected(
                sourceRelativePath,
                PageClassificationKind.Empty,
                "The page contains a frame but no substantial readable content.",
                evidence,
                diagnostics,
                action);
        }

        if (empty)
        {
            return Rejected(
                sourceRelativePath,
                PageClassificationKind.Empty,
                "The page has no visible text or selected content.",
                evidence,
                diagnostics,
                action);
        }

        if (placeholder && contentIsWeak)
        {
            return Rejected(
                sourceRelativePath,
                PageClassificationKind.Placeholder,
                "The page contains placeholder or maintenance text without substantial document content.",
                evidence,
                diagnostics,
                action);
        }

        if (interstitial && contentIsWeak)
        {
            return Rejected(
                sourceRelativePath,
                PageClassificationKind.Interstitial,
                "The page appears to be a browser/security interstitial without substantial document content.",
                evidence,
                diagnostics,
                action);
        }

        if (chromeOnly)
        {
            return Rejected(
                sourceRelativePath,
                PageClassificationKind.ChromeOnly,
                "Visible content is dominated by website chrome and no content candidate was selected.",
                evidence,
                diagnostics,
                action);
        }

        if (clearErrorPage)
        {
            return Rejected(
                sourceRelativePath,
                PageClassificationKind.ErrorPage,
                "Multiple independent signals identify an error or failed-response page.",
                evidence,
                diagnostics,
                action);
        }

        if (uncertainErrorClassification)
        {
            diagnostics.Add("Error-page indicators are inconclusive; the page was routed to review rather than discarded.");
            return CreateLowConfidenceResult(
                sourceRelativePath,
                PageClassificationKind.Unknown,
                evidence,
                diagnostics,
                action,
                forceReview: true);
        }

        if (contentSelection?.NeedsReview == true)
        {
            diagnostics.Add("Content candidate selection requires review; its uncertainty is preserved.");
            return CreateLowConfidenceResult(
                sourceRelativePath,
                PageClassificationKind.Content,
                evidence,
                diagnostics,
                action,
                forceReview: true);
        }

        var confidence = DetermineContentConfidence(
            contentSelection,
            selectedContentLength,
            minimumContentLength,
            linkDensity,
            chromeRatio,
            hasTitle,
            visibleText.Length,
            loadingDiagnostics);
        if (confidence == PageConfidenceCategory.Low)
        {
            diagnostics.Add($"Page confidence is low; configured lowConfidenceAction is '{action}'.");
            return CreateLowConfidenceResult(
                sourceRelativePath,
                PageClassificationKind.Content,
                evidence,
                diagnostics,
                action,
                forceReview: false);
        }

        AddEvidence(evidence, "classification", "substantive-content", "No decisive error signal outweighed the available document-content evidence.");
        return new ErrorPageClassificationResult(
            sourceRelativePath,
            PageClassificationKind.Content,
            PageDisposition.Continue,
            confidence,
            rejectionReason: null,
            evidence,
            diagnostics,
            action);
    }

    private static PageConfidenceCategory DetermineContentConfidence(
        ContentCandidateSelectionResult? contentSelection,
        int selectedContentLength,
        int minimumContentLength,
        double linkDensity,
        double chromeRatio,
        bool hasTitle,
        int visibleTextLength,
        IReadOnlyList<HtmlDecodingDiagnostic>? loadingDiagnostics)
    {
        if (contentSelection is { NeedsReview: true } ||
            loadingDiagnostics?.Any(diagnostic => diagnostic.RequiresReview) == true ||
            contentSelection?.Source == ContentCandidateSelectionSource.GenericFallback &&
            contentSelection.SelectedCandidates.Any(candidate =>
                candidate.Element.TagName.Equals("BODY", StringComparison.OrdinalIgnoreCase)) ||
            linkDensity > 0.80)
        {
            return PageConfidenceCategory.Low;
        }

        var enoughSelectedText = selectedContentLength >= minimumContentLength;
        var trustedSelection = contentSelection?.Source is
            ContentCandidateSelectionSource.ConfiguredSelector or
            ContentCandidateSelectionSource.DiscoveredTemplate;
        if (enoughSelectedText && (trustedSelection || contentSelection is { Confidence: >= 0.72 }) &&
            hasTitle && chromeRatio < 0.50 && linkDensity <= 0.60)
        {
            return PageConfidenceCategory.High;
        }

        if (visibleTextLength >= minimumContentLength &&
            linkDensity <= 0.80 &&
            contentSelection is not { NeedsReview: true })
        {
            return PageConfidenceCategory.Medium;
        }

        if (selectedContentLength >= Math.Max(80, minimumContentLength / 2))
        {
            return PageConfidenceCategory.Medium;
        }

        return PageConfidenceCategory.Low;
    }

    private static ErrorPageClassificationResult CreateLowConfidenceResult(
        string sourceRelativePath,
        PageClassificationKind kind,
        IReadOnlyList<PageClassificationEvidence> evidence,
        IReadOnlyList<string> diagnostics,
        string action,
        bool forceReview)
    {
        var disposition = forceReview
            ? PageDisposition.NeedsReview
            : action.ToLowerInvariant() switch
            {
                "extract" => PageDisposition.Continue,
                "skip" => PageDisposition.SkipLowConfidence,
                _ => PageDisposition.NeedsReview
            };
        var adjustedDiagnostics = diagnostics.ToList();
        if (disposition == PageDisposition.SkipLowConfidence)
        {
            adjustedDiagnostics.Add("Page was marked to skip by the configured low-confidence action; its source remains unchanged.");
        }
        else if (disposition == PageDisposition.Continue)
        {
            adjustedDiagnostics.Add("Page is allowed to continue by the configured low-confidence action; its low-confidence status remains recorded.");
        }

        return new ErrorPageClassificationResult(
            sourceRelativePath,
            kind,
            disposition,
            PageConfidenceCategory.Low,
            rejectionReason: null,
            evidence,
            adjustedDiagnostics,
            action);
    }

    private static ErrorPageClassificationResult Rejected(
        string sourceRelativePath,
        PageClassificationKind kind,
        string reason,
        IReadOnlyList<PageClassificationEvidence> evidence,
        IReadOnlyList<string> diagnostics,
        string lowConfidenceAction) =>
        new(
            sourceRelativePath,
            kind,
            PageDisposition.Reject,
            PageConfidenceCategory.Rejected,
            reason,
            evidence,
            diagnostics,
            lowConfidenceAction);

    private static int GetSelectedContentLength(ContentCandidateSelectionResult? selection)
    {
        if (selection is null || selection.NeedsReview || selection.SelectedCandidates.Count == 0)
        {
            return 0;
        }

        return selection.SelectedCandidates
            .Select(candidate => HtmlTextUtilities.GetVisibleText(candidate.Element).Length)
            .Sum();
    }

    private static string GetMetadataText(IDocument document) =>
        string.Join(
            " ",
            document.QuerySelectorAll(
                    "meta[name='description'], meta[property='og:title'], meta[property='og:description'], " +
                            "meta[name='status'], meta[name='http-status']")
                .Select(meta => meta.GetAttribute("content"))
                .Where(value => !string.IsNullOrWhiteSpace(value))!);

    private static bool ContainsAny(string text, IEnumerable<string> phrases) =>
        phrases.Any(phrase => text.Contains(phrase, StringComparison.OrdinalIgnoreCase));

    private static bool MatchesConfiguredPattern(string text, IEnumerable<string>? patterns) =>
        patterns?.Any(pattern =>
            !string.IsNullOrWhiteSpace(pattern) &&
            text.Contains(pattern.Trim(), StringComparison.OrdinalIgnoreCase)) == true;

    private static bool HasKnownErrorSelector(IDocument document)
    {
        foreach (var element in document.QuerySelectorAll("[id], [class], [data-error]"))
        {
            var identity = string.Join(
                " ",
                element.GetAttribute("id"),
                element.GetAttribute("class"),
                element.GetAttribute("data-error"));
            if (ContainsAny(identity, new[]
                {
                    "error", "not-found", "notfound", "access-denied", "forbidden", "server-failure"
                }))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasErrorStatusMetadata(IDocument document) =>
        document.QuerySelectorAll("meta[name], meta[http-equiv]")
            .Any(meta =>
            {
                var name = meta.GetAttribute("name") ?? meta.GetAttribute("http-equiv") ?? string.Empty;
                var content = meta.GetAttribute("content") ?? string.Empty;
                return (name.Contains("status", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("error", StringComparison.OrdinalIgnoreCase)) &&
                       Regex.IsMatch(content, @"\b[45]\d\d\b", RegexOptions.CultureInvariant);
            });

    private static bool HasKnownErrorTemplate(DiscoveredTemplate? template)
    {
        if (template is null || template.SimilarityConfidence < 0.60)
        {
            return false;
        }

        return template.Evidence
            .Where(evidence =>
                evidence.Category is "stable-id" or "stable-class-token" or "ancestor-path")
            .Any(evidence =>
            {
                var words = Regex.Split(evidence.Feature, @"[^a-zA-Z0-9]+");
                return words.Any(ErrorTemplateTokens.Contains);
            });
    }

    private static bool HasMetaRefresh(IDocument document) =>
        document.QuerySelectorAll("meta[http-equiv]")
            .Any(meta => string.Equals(
                meta.GetAttribute("http-equiv")?.Trim(),
                "refresh",
                StringComparison.OrdinalIgnoreCase));

    private static bool HasCanonicalMetadata(IDocument document) =>
        document.QuerySelector("link[rel~='canonical'][href], meta[property='og:url'][content]") is not null;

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

    private static bool HasChromeAncestor(IElement element)
    {
        for (var current = element.ParentElement; current is not null; current = current.ParentElement)
        {
            if (current.TagName is "HEADER" or "NAV" or "FOOTER" or "ASIDE")
            {
                return true;
            }
        }

        return false;
    }

    private static void AddLoadingEvidence(
        IReadOnlyList<HtmlDecodingDiagnostic>? loadingDiagnostics,
        ICollection<PageClassificationEvidence> evidence)
    {
        if (loadingDiagnostics is null)
        {
            return;
        }

        foreach (var diagnostic in loadingDiagnostics.Where(item => item.RequiresReview))
        {
            AddEvidence(evidence, "html-loading", "load-review-warning", diagnostic.Message);
        }
    }

    private static void AddEvidence(
        ICollection<PageClassificationEvidence> evidence,
        string category,
        string signal,
        string description)
    {
        if (!evidence.Any(item => item.Signal == signal && item.Description == description))
        {
            evidence.Add(new PageClassificationEvidence(category, signal, description));
        }
    }
}
