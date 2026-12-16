using System.Text.Json;
using AngleSharp.Dom;
using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class PageTitleDetectionService
{
    private static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private static readonly char[] BrandingSeparators = { '|', '-', '\u2013', '\u2014', ':', '/' };
    private static readonly string[] ReliableMetadataNames =
    {
        "title", "dc.title", "dcterms.title", "citation_title", "citation-title"
    };

    public PageTitleDetectionResult Detect(
        WebsiteTemplateDiscoveryResult websiteTemplates,
        IReadOnlyList<HtmlDocumentLoadResult> loadedPages,
        HtmlDocumentLoadResult page,
        ErrorPageClassificationResult pageClassification,
        ContentCandidateSelectionResult? contentSelection = null,
        PageConfigurationResolution? configuration = null,
        ArticleHeaderExtractionResult? articleHeader = null)
    {
        ArgumentNullException.ThrowIfNull(websiteTemplates);
        ArgumentNullException.ThrowIfNull(loadedPages);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(pageClassification);

        var diagnostics = new List<string>();
        var evidence = new List<PageTitleEvidence>();
        if (!PathComparer.Equals(page.SourceRelativePath, pageClassification.SourceRelativePath))
        {
            diagnostics.Add("Page classification source path does not match the page; title detection requires review.");
            return Result(websiteTemplates, page.SourceRelativePath, null, PageTitleSource.None, null, null, evidence, diagnostics, true);
        }

        if (pageClassification.IsRejected)
        {
            diagnostics.Add("Rejected error or non-content pages are not assigned a document title.");
            return Result(websiteTemplates, page.SourceRelativePath, null, PageTitleSource.None, null, null, evidence, diagnostics, false);
        }

        if (page.Document is null || !page.IsSuccessful)
        {
            diagnostics.Add("Page HTML is unavailable; title detection requires review.");
            return Result(websiteTemplates, page.SourceRelativePath, null, PageTitleSource.None, null, null, evidence, diagnostics, true);
        }
        articleHeader ??= new ArticleHeaderExtractionService().Extract(page.Document);

        var knownPagePaths = websiteTemplates.PageSummaries
            .Select(summary => summary.SourceRelativePath)
            .ToHashSet(PathComparer);
        if (!knownPagePaths.Contains(page.SourceRelativePath))
        {
            diagnostics.Add("Page is not part of this website's template-discovery result; title detection requires review.");
            return Result(websiteTemplates, page.SourceRelativePath, null, PageTitleSource.None, null, null, evidence, diagnostics, true);
        }

        var pageMap = BuildWebsitePageMap(websiteTemplates, loadedPages, page, diagnostics);
        var websiteScopeUncertain = websiteTemplates.Website.IsAmbiguous ||
                                    websiteTemplates.Website.IsProvisional;
        if (websiteScopeUncertain)
        {
            diagnostics.Add("Website identity is ambiguous or provisional; cross-page branding proof is unavailable.");
        }

        var configurationAmbiguous = configuration?.Status == ConfigurationResolutionStatus.Ambiguous;
        if (configurationAmbiguous)
        {
            diagnostics.Add("Page configuration is ambiguous; configured title values and selectors were not used.");
        }

        var configuredPageTitle = configuration is not null && !configurationAmbiguous
            ? configuration.Profile.PageTitle.Value
            : null;
        if (!string.IsNullOrWhiteSpace(configuredPageTitle))
        {
            evidence.Add(new PageTitleEvidence(
                PageTitleSource.ConfiguredPageRule,
                configuredPageTitle,
                $"The exact page title is configured by {configuration!.Profile.PageTitle.Source}."));
            return CreateTitleResult(
                websiteTemplates,
                page,
                configuredPageTitle,
                PageTitleSource.ConfiguredPageRule,
                null,
                null,
                evidence,
                diagnostics,
                pageClassification,
                configuration,
                websiteScopeUncertain);
        }

        if (configuration is not null && !configurationAmbiguous)
        {
            foreach (var selector in configuration.Profile.TitleSelectors.Value)
            {
                var match = page.Document.QuerySelector(selector);
                var selectedTitle = GetElementTitle(match);
                if (!string.IsNullOrWhiteSpace(selectedTitle))
                {
                    evidence.Add(new PageTitleEvidence(
                        PageTitleSource.ConfiguredSelector,
                        selectedTitle,
                        $"The first configured title selector with text is '{selector}' ({configuration.Profile.TitleSelectors.Source})."));
                    return CreateTitleResult(
                        websiteTemplates,
                        page,
                        selectedTitle,
                        PageTitleSource.ConfiguredSelector,
                        selector,
                        null,
                        evidence,
                        diagnostics,
                        pageClassification,
                        configuration,
                        websiteScopeUncertain);
                }
            }

            if (configuration.Profile.TitleSelectors.Value.Count > 0)
            {
                diagnostics.Add("Configured title selectors did not produce a non-empty title; lower-priority title sources were checked.");
            }
        }

        var h1 = GetPrimaryH1(contentSelection, page.Document);
        if (!string.IsNullOrWhiteSpace(h1))
        {
            evidence.Add(new PageTitleEvidence(
                PageTitleSource.PrimaryDocumentH1,
                h1,
                "The title was taken from the primary document H1."));
            return CreateTitleResult(
                websiteTemplates,
                page,
                h1,
                PageTitleSource.PrimaryDocumentH1,
                null,
                null,
                evidence,
                diagnostics,
                pageClassification,
                configuration,
                websiteScopeUncertain);
        }

        var metadataTitle = GetReliableMetadataTitle(page.Document);
        if (!string.IsNullOrWhiteSpace(metadataTitle))
        {
            evidence.Add(new PageTitleEvidence(
                PageTitleSource.Metadata,
                metadataTitle,
                "The title was taken from reliable document title metadata."));
            return CreateTitleResult(
                websiteTemplates,
                page,
                metadataTitle,
                PageTitleSource.Metadata,
                null,
                null,
                evidence,
                diagnostics,
                pageClassification,
                configuration,
                websiteScopeUncertain);
        }

        var openGraphTitle = GetMetaContent(page.Document, "property", "og:title");
        if (!string.IsNullOrWhiteSpace(openGraphTitle))
        {
            evidence.Add(new PageTitleEvidence(
                PageTitleSource.OpenGraph,
                openGraphTitle,
                "The title was taken from Open Graph metadata."));
            return CreateTitleResult(
                websiteTemplates,
                page,
                openGraphTitle,
                PageTitleSource.OpenGraph,
                null,
                null,
                evidence,
                diagnostics,
                pageClassification,
                configuration,
                websiteScopeUncertain);
        }

        var structuredDataTitle = GetStructuredDataTitle(page.Document, diagnostics);
        if (!string.IsNullOrWhiteSpace(structuredDataTitle))
        {
            evidence.Add(new PageTitleEvidence(
                PageTitleSource.StructuredData,
                structuredDataTitle,
                "The title was taken from structured document data."));
            return CreateTitleResult(
                websiteTemplates,
                page,
                structuredDataTitle,
                PageTitleSource.StructuredData,
                null,
                null,
                evidence,
                diagnostics,
                pageClassification,
                configuration,
                websiteScopeUncertain);
        }

        if (!string.IsNullOrWhiteSpace(articleHeader.Title))
        {
            evidence.Add(new PageTitleEvidence(
                PageTitleSource.ArticleHeader,
                articleHeader.Title,
                $"The title came from a visually prominent article header followed by adjacent publication metadata at {articleHeader.TitleElementPath}."));
            return CreateTitleResult(
                websiteTemplates,
                page,
                articleHeader.Title,
                PageTitleSource.ArticleHeader,
                null,
                null,
                evidence,
                diagnostics,
                pageClassification,
                configuration,
                websiteScopeUncertain);
        }

        var htmlTitle = ReadTitle(page.Document.QuerySelector("title")?.TextContent);
        if (!string.IsNullOrWhiteSpace(htmlTitle))
        {
            evidence.Add(new PageTitleEvidence(
                PageTitleSource.HtmlTitle,
                htmlTitle,
                "The title was taken from the HTML TITLE element."));
            var branding = GetConfiguredBranding(configuration, configurationAmbiguous);
            if (branding is not null)
            {
                return CreateTitleResult(
                    websiteTemplates,
                    page,
                    htmlTitle,
                    PageTitleSource.HtmlTitle,
                    null,
                    new BrandingCandidate(
                        branding,
                        null,
                        TitleBrandingEvidenceSource.Configuration,
                        1,
                        pageMap.Count,
                        $"The configured branding phrase '{branding}' was applied."),
                    evidence,
                    diagnostics,
                    pageClassification,
                    configuration,
                    websiteScopeUncertain);
            }

            if (!websiteScopeUncertain)
            {
                var inferredBrand = InferBranding(pageMap.Values);
                if (inferredBrand is not null)
                {
                    diagnostics.Add(inferredBrand.Description);
                    return CreateTitleResult(
                        websiteTemplates,
                        page,
                        htmlTitle,
                        PageTitleSource.HtmlTitle,
                        null,
                        inferredBrand,
                        evidence,
                        diagnostics,
                        pageClassification,
                        configuration,
                        websiteScopeUncertain);
                }
            }

            return CreateTitleResult(
                websiteTemplates,
                page,
                htmlTitle,
                PageTitleSource.HtmlTitle,
                null,
                null,
                evidence,
                diagnostics,
                pageClassification,
                configuration,
                websiteScopeUncertain);
        }

        var directoryTitle = IsIndexPage(page.SourceRelativePath)
            ? GetContainingDirectoryName(page.SourceRelativePath, websiteTemplates.Website.SourceDirectory)
            : null;
        if (!string.IsNullOrWhiteSpace(directoryTitle))
        {
            evidence.Add(new PageTitleEvidence(
                PageTitleSource.DirectoryName,
                directoryTitle,
                "The containing directory name is used as the fallback title for an index page."));
            return CreateTitleResult(
                websiteTemplates,
                page,
                directoryTitle,
                PageTitleSource.DirectoryName,
                null,
                null,
                evidence,
                diagnostics,
                pageClassification,
                configuration,
                websiteScopeUncertain);
        }

        var filenameTitle = GetFileNameWithoutExtension(page.SourceRelativePath);
        if (!string.IsNullOrWhiteSpace(filenameTitle))
        {
            evidence.Add(new PageTitleEvidence(
                PageTitleSource.SourceFileName,
                filenameTitle,
                "The source filename without its extension is the final title fallback."));
            return CreateTitleResult(
                websiteTemplates,
                page,
                filenameTitle,
                PageTitleSource.SourceFileName,
                null,
                null,
                evidence,
                diagnostics,
                pageClassification,
                configuration,
                websiteScopeUncertain);
        }

        diagnostics.Add("No title source or filename fallback was available.");
        return Result(
            websiteTemplates,
            page.SourceRelativePath,
            null,
            PageTitleSource.None,
            null,
            null,
            evidence,
            diagnostics,
            requiresReview: true);
    }

    private static PageTitleDetectionResult CreateTitleResult(
        WebsiteTemplateDiscoveryResult websiteTemplates,
        HtmlDocumentLoadResult page,
        string title,
        PageTitleSource source,
        string? matchedSelector,
        BrandingCandidate? branding,
        List<PageTitleEvidence> evidence,
        List<string> diagnostics,
        ErrorPageClassificationResult pageClassification,
        PageConfigurationResolution? configuration,
        bool websiteScopeUncertain)
    {
        var filenameTitle = title;
        TitleBrandingEvidence? brandingEvidence = null;
        if (source == PageTitleSource.HtmlTitle &&
            branding is not null &&
            TryRemoveBranding(
                title,
                branding.BrandText,
                branding.Position,
                out var strippedTitle,
                out var appliedPosition))
        {
            filenameTitle = strippedTitle;
            brandingEvidence = new TitleBrandingEvidence(
                branding.BrandText,
                appliedPosition,
                branding.Source,
                branding.SupportingPageCount,
                branding.ComparedPageCount,
                branding.Description);
        }
        else if (source == PageTitleSource.HtmlTitle && branding is not null)
        {
            diagnostics.Add($"Branding phrase '{branding.BrandText}' did not match a complete title prefix or suffix; it was retained.");
        }

        var requiresReview = pageClassification.RequiresReview ||
                             page.RequiresReview ||
                             configuration?.NeedsReview == true ||
                             configuration?.Status == ConfigurationResolutionStatus.Ambiguous ||
                             websiteScopeUncertain;
        return Result(
            websiteTemplates,
            page.SourceRelativePath,
            title,
            source,
            matchedSelector,
            brandingEvidence,
            evidence,
            diagnostics,
            requiresReview,
            filenameTitle);
    }

    private static Dictionary<string, HtmlDocumentLoadResult> BuildWebsitePageMap(
        WebsiteTemplateDiscoveryResult websiteTemplates,
        IReadOnlyList<HtmlDocumentLoadResult> loadedPages,
        HtmlDocumentLoadResult targetPage,
        ICollection<string> diagnostics)
    {
        var knownPagePaths = websiteTemplates.PageSummaries
            .Select(summary => summary.SourceRelativePath)
            .ToHashSet(PathComparer);
        var pagesByPath = new Dictionary<string, HtmlDocumentLoadResult>(PathComparer);
        var duplicatePaths = new HashSet<string>(PathComparer);
        var ignoredForeignPages = false;
        foreach (var loadedPage in loadedPages)
        {
            if (!knownPagePaths.Contains(loadedPage.SourceRelativePath))
            {
                ignoredForeignPages = true;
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
            diagnostics.Add($"Duplicate loaded-page results for '{duplicatePath}' were excluded from branding analysis.");
        }

        if (ignoredForeignPages)
        {
            diagnostics.Add("Loaded pages outside this website's template-discovery result were ignored.");
        }

        pagesByPath[targetPage.SourceRelativePath] = targetPage;
        return pagesByPath;
    }

    private static string? GetConfiguredBranding(
        PageConfigurationResolution? configuration,
        bool configurationAmbiguous) =>
        configuration is not null && !configurationAmbiguous
            ? configuration.Profile.BrandingPattern.Value
            : null;

    private static string? GetElementTitle(IElement? element)
    {
        if (element is null)
        {
            return null;
        }

        return ReadTitle(element.GetAttribute("content")) ??
               ReadTitle(element.GetAttribute("datetime")) ??
               ReadTitle(element.GetAttribute("title")) ??
               ReadTitle(HtmlTextUtilities.GetVisibleText(element));
    }

    private static string? GetPrimaryH1(ContentCandidateSelectionResult? contentSelection, IDocument document)
    {
        if (contentSelection is { SelectedCandidates.Count: > 0 })
        {
            foreach (var candidate in contentSelection.SelectedCandidates)
            {
                var root = candidate.Element;
                var heading = root.TagName.Equals("H1", StringComparison.OrdinalIgnoreCase)
                    ? root
                    : root.QuerySelector("h1");
                var text = ReadTitle(heading is null ? null : HtmlTextUtilities.GetVisibleText(heading));
                if (text is not null)
                {
                    return text;
                }
            }
        }

        return ReadTitle(document.QuerySelector("h1") is { } primaryHeading
            ? HtmlTextUtilities.GetVisibleText(primaryHeading)
            : null);
    }

    private static string? GetReliableMetadataTitle(IDocument document)
    {
        foreach (var preferredName in ReliableMetadataNames)
        {
            var metadata = document.QuerySelectorAll("meta")
                .FirstOrDefault(element =>
                    string.Equals(
                        NormalizeMetadataName(element.GetAttribute("name") ?? element.GetAttribute("property")),
                        preferredName,
                        StringComparison.OrdinalIgnoreCase));
            var title = ReadTitle(metadata?.GetAttribute("content"));
            if (title is not null)
            {
                return title;
            }
        }

        return null;
    }

    private static string? GetMetaContent(IDocument document, string attribute, string value)
    {
        var metadata = document.QuerySelectorAll("meta")
            .FirstOrDefault(element =>
                string.Equals(element.GetAttribute(attribute)?.Trim(), value, StringComparison.OrdinalIgnoreCase));
        return ReadTitle(metadata?.GetAttribute("content"));
    }

    private static string? GetStructuredDataTitle(IDocument document, ICollection<string> diagnostics)
    {
        var microdataHeadline = document.QuerySelectorAll("[itemprop]")
            .FirstOrDefault(element => HasItemProperty(element, "headline"));
        var title = GetElementTitle(microdataHeadline);
        if (title is not null)
        {
            return title;
        }

        var microdataName = document.QuerySelectorAll("[itemprop]")
            .FirstOrDefault(element => HasItemProperty(element, "name"));
        title = GetElementTitle(microdataName);
        if (title is not null)
        {
            return title;
        }

        foreach (var script in document.QuerySelectorAll("script[type='application/ld+json']"))
        {
            try
            {
                using var json = JsonDocument.Parse(script.TextContent);
                var objects = EnumerateObjects(json.RootElement).ToArray();
                var documentObjects = objects
                    .Where(IsDocumentStructuredData)
                    .ToArray();
                var nonSiteObjects = objects
                    .Where(IsNotSiteStructuredData)
                    .ToArray();
                title = FindJsonProperty(documentObjects, "headline") ??
                        FindJsonProperty(documentObjects, "name") ??
                        FindJsonProperty(nonSiteObjects, "headline") ??
                        FindJsonProperty(nonSiteObjects, "name");
                if (title is not null)
                {
                    return title;
                }
            }
            catch (JsonException exception)
            {
                diagnostics.Add($"A JSON-LD block could not be parsed while looking for a title: {exception.Message}");
            }
        }

        return null;
    }

    private static IEnumerable<JsonElement> EnumerateObjects(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            yield return element;
            foreach (var property in element.EnumerateObject())
            {
                if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                {
                    foreach (var nested in EnumerateObjects(property.Value))
                    {
                        yield return nested;
                    }
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var nested in EnumerateObjects(item))
                {
                    yield return nested;
                }
            }
        }
    }

    private static bool IsDocumentStructuredData(JsonElement value)
    {
        if (!value.TryGetProperty("@type", out var type))
        {
            return false;
        }

        var types = type.ValueKind switch
        {
            JsonValueKind.String => new[] { type.GetString() ?? string.Empty },
            JsonValueKind.Array => type.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString() ?? string.Empty)
                .ToArray(),
            _ => Array.Empty<string>()
        };
        return types.Any(name =>
            name.EndsWith("Article", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("WebPage", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("CreativeWork", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("Book", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("Chapter", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("Report", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsNotSiteStructuredData(JsonElement value)
    {
        if (!value.TryGetProperty("@type", out var type))
        {
            return true;
        }

        var types = type.ValueKind switch
        {
            JsonValueKind.String => new[] { type.GetString() ?? string.Empty },
            JsonValueKind.Array => type.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString() ?? string.Empty)
                .ToArray(),
            _ => Array.Empty<string>()
        };
        return !types.Any(name =>
            name.EndsWith("WebSite", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("Organization", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("Person", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("Brand", StringComparison.OrdinalIgnoreCase));
    }

    private static string? FindJsonProperty(IEnumerable<JsonElement> objects, string propertyName)
    {
        foreach (var value in objects)
        {
            if (value.TryGetProperty(propertyName, out var property) &&
                property.ValueKind == JsonValueKind.String)
            {
                var title = ReadTitle(property.GetString());
                if (title is not null)
                {
                    return title;
                }
            }
        }

        return null;
    }

    private static bool HasItemProperty(IElement element, string propertyName) =>
        (element.GetAttribute("itemprop") ?? string.Empty)
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        .Contains(propertyName, StringComparer.OrdinalIgnoreCase);

    private static string NormalizeMetadataName(string? value) =>
        (value ?? string.Empty).Trim().Replace(" ", string.Empty, StringComparison.Ordinal);

    private static BrandingCandidate? InferBranding(IEnumerable<HtmlDocumentLoadResult> sitePages)
    {
        var titles = sitePages
            .Where(IsUsablePage)
            .OrderBy(page => page.SourceRelativePath, PathComparer)
            .ThenBy(page => page.SourceRelativePath, StringComparer.Ordinal)
            .Select(page => (page.SourceRelativePath, Title: ReadTitle(page.Document!.QuerySelector("title")?.TextContent)))
            .Where(item => item.Title is not null)
            .ToArray();
        if (titles.Length < 2)
        {
            return null;
        }

        var candidates = new Dictionary<string, BrandSupport>(StringComparer.OrdinalIgnoreCase);
        foreach (var (sourceRelativePath, title) in titles)
        {
            AddBrandCandidate(candidates, sourceRelativePath, title!, TitleBrandingPosition.Prefix);
            AddBrandCandidate(candidates, sourceRelativePath, title!, TitleBrandingPosition.Suffix);
        }

        var minimumSupport = Math.Max(2, (int)Math.Ceiling(titles.Length * 2.0 / 3.0));
        var supported = candidates.Values
            .Where(candidate =>
                candidate.Paths.Count >= minimumSupport &&
                candidate.DocumentTitles.Count >= 2)
            .OrderByDescending(candidate => candidate.Paths.Count)
            .ThenBy(candidate => candidate.BrandText, StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate.Position)
            .ToArray();
        if (supported.Length == 0 ||
            supported.Length > 1 && supported[0].Paths.Count == supported[1].Paths.Count)
        {
            return null;
        }

        var best = supported[0];
        return new BrandingCandidate(
            best.BrandText,
            best.Position,
            TitleBrandingEvidenceSource.CrossPageConsistency,
            best.Paths.Count,
            titles.Length,
            $"The same site-brand phrase occurs in the same title position on {best.Paths.Count} of {titles.Length} pages with distinct document titles.");
    }

    private static void AddBrandCandidate(
        IDictionary<string, BrandSupport> candidates,
        string sourceRelativePath,
        string title,
        TitleBrandingPosition position)
    {
        if (!TryGetEdgeBranding(title, position, out var brand, out var documentTitle) ||
            brand.Length < 3 ||
            !brand.Any(char.IsLetter))
        {
            return;
        }

        var key = $"{position}:{brand}";
        if (!candidates.TryGetValue(key, out var support))
        {
            support = new BrandSupport(brand, position);
            candidates.Add(key, support);
        }

        support.Paths.Add(sourceRelativePath);
        support.DocumentTitles.Add(documentTitle);
    }

    private static bool TryGetEdgeBranding(
        string title,
        TitleBrandingPosition position,
        out string brand,
        out string documentTitle)
    {
        var separatorIndex = position == TitleBrandingPosition.Prefix
            ? title.IndexOfAny(BrandingSeparators)
            : title.LastIndexOfAny(BrandingSeparators);
        if (separatorIndex < 0)
        {
            brand = string.Empty;
            documentTitle = string.Empty;
            return false;
        }

        brand = position == TitleBrandingPosition.Prefix
            ? ReadTitle(title[..separatorIndex]) ?? string.Empty
            : ReadTitle(title[(separatorIndex + 1)..]) ?? string.Empty;
        documentTitle = position == TitleBrandingPosition.Prefix
            ? ReadTitle(title[(separatorIndex + 1)..]) ?? string.Empty
            : ReadTitle(title[..separatorIndex]) ?? string.Empty;
        return brand.Length > 0 && documentTitle.Length > 0;
    }

    private static bool TryRemoveBranding(
        string title,
        string brand,
        TitleBrandingPosition? position,
        out string strippedTitle,
        out TitleBrandingPosition appliedPosition)
    {
        var positions = position is { } configuredPosition
            ? new[] { configuredPosition }
            : new[] { TitleBrandingPosition.Suffix, TitleBrandingPosition.Prefix };
        foreach (var candidatePosition in positions)
        {
            if (TryRemoveBrandingAtPosition(title, brand, candidatePosition, out strippedTitle))
            {
                appliedPosition = candidatePosition;
                return true;
            }
        }

        strippedTitle = title;
        appliedPosition = position ?? TitleBrandingPosition.Suffix;
        return false;
    }

    private static bool TryRemoveBrandingAtPosition(
        string title,
        string brand,
        TitleBrandingPosition position,
        out string strippedTitle)
    {
        if (position == TitleBrandingPosition.Suffix &&
            title.EndsWith(brand, StringComparison.OrdinalIgnoreCase))
        {
            var prefix = title[..^brand.Length];
            var separator = prefix.TrimEnd();
            if (separator.Length > 0 && IsBrandSeparator(separator[^1]))
            {
                strippedTitle = HtmlTextUtilities.NormalizeWhitespace(
                    separator[..^1].TrimEnd(BrandingSeparators));
                if (strippedTitle.Length > 0)
                {
                    return true;
                }
            }
        }

        if (position == TitleBrandingPosition.Prefix &&
            title.StartsWith(brand, StringComparison.OrdinalIgnoreCase))
        {
            var suffix = title[brand.Length..].TrimStart();
            if (suffix.Length > 0 && IsBrandSeparator(suffix[0]))
            {
                strippedTitle = HtmlTextUtilities.NormalizeWhitespace(
                    suffix[1..].TrimStart(BrandingSeparators));
                if (strippedTitle.Length > 0)
                {
                    return true;
                }
            }
        }

        strippedTitle = title;
        return false;
    }

    private static bool IsBrandSeparator(char value) => BrandingSeparators.Contains(value);

    private static bool IsIndexPage(string sourceRelativePath)
    {
        var filename = GetFileNameWithoutExtension(sourceRelativePath);
        return string.Equals(filename, "index", StringComparison.OrdinalIgnoreCase) &&
               (sourceRelativePath.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
                sourceRelativePath.EndsWith(".htm", StringComparison.OrdinalIgnoreCase));
    }

    private static string? GetContainingDirectoryName(string sourceRelativePath, string websiteSourceDirectory)
    {
        var normalizedPath = sourceRelativePath.Replace('\\', '/').Trim('/');
        var lastSeparator = normalizedPath.LastIndexOf('/');
        if (lastSeparator >= 0)
        {
            return normalizedPath[(normalizedPath.LastIndexOf('/', lastSeparator - 1) + 1)..lastSeparator];
        }

        var normalizedWebsiteRoot = websiteSourceDirectory.Replace('\\', '/').Trim('/');
        var rootSeparator = normalizedWebsiteRoot.LastIndexOf('/');
        var rootName = rootSeparator < 0 ? normalizedWebsiteRoot : normalizedWebsiteRoot[(rootSeparator + 1)..];
        return ReadTitle(rootName);
    }

    private static string? GetFileNameWithoutExtension(string sourceRelativePath)
    {
        var normalizedPath = sourceRelativePath.Replace('\\', '/').Trim('/');
        var lastSeparator = normalizedPath.LastIndexOf('/');
        var filename = lastSeparator < 0 ? normalizedPath : normalizedPath[(lastSeparator + 1)..];
        var extensionIndex = filename.LastIndexOf('.');
        return ReadTitle(extensionIndex < 0 ? filename : filename[..extensionIndex]);
    }

    private static string? ReadTitle(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsUsablePage(HtmlDocumentLoadResult page) =>
        page.Document is not null && page.IsSuccessful && !page.RequiresReview;

    private static PageTitleDetectionResult Result(
        WebsiteTemplateDiscoveryResult websiteTemplates,
        string sourceRelativePath,
        string? title,
        PageTitleSource source,
        string? matchedSelector,
        TitleBrandingEvidence? branding,
        IReadOnlyList<PageTitleEvidence> evidence,
        IReadOnlyList<string> diagnostics,
        bool requiresReview,
        string? filenameTitle = null) =>
        new(
            websiteTemplates.Website.Name,
            sourceRelativePath,
            title,
            filenameTitle ?? title,
            source,
            matchedSelector,
            branding,
            evidence.ToArray(),
            diagnostics.ToArray(),
            requiresReview);

    private sealed class BrandSupport(string brandText, TitleBrandingPosition position)
    {
        public string BrandText { get; } = brandText;
        public TitleBrandingPosition Position { get; } = position;
        public HashSet<string> Paths { get; } = new(PathComparer);
        public HashSet<string> DocumentTitles { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed record BrandingCandidate(
        string BrandText,
        TitleBrandingPosition? Position,
        TitleBrandingEvidenceSource Source,
        int SupportingPageCount,
        int ComparedPageCount,
        string Description);
}
