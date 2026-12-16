using System.Security.Cryptography;
using AngleSharp.Html.Dom;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Html;

namespace WebsiteMarkdownExtractor.Review;

public sealed class ReviewPreview
{
    public string SourceHtml { get; init; } = "";
    public string RawHtml { get; init; } = "";
    public string Markdown { get; init; } = "";
    public string RawMarkdown { get; init; } = "";
    public string Diagnostics { get; init; } = "";
    public string[] DiagnosticItems { get; init; } = Array.Empty<string>();
    public string[] LossLedger { get; init; } = Array.Empty<string>();
    public string? SourceStatus { get; init; }
    public string? Disposition { get; init; }
    public string? DispositionReason { get; init; }
    public bool PreviewOnly { get; init; } = true;
    public bool HasAcceptedExtractionPreview { get; init; }
    public bool PreviewRequiresReview { get; init; }
    public string? CompletenessStatus { get; init; }
    public string RenderedMarkdownHtml { get; init; } = "";
    public HtmlEncodingEvidence? EncodingEvidence { get; init; }
    public int ReplacementCharacterCount { get; init; }
    public bool EncodingRequiresReview { get; init; }
}

public sealed class ReviewPreviewService
{
    private readonly HtmlDocumentLoader _htmlLoader = new();
    private readonly ExtractorConfiguration? _configuration;

    public ReviewPreviewService(ExtractorConfiguration? configuration = null)
    {
        _configuration = configuration;
    }

    public async Task<ReviewPreview> GenerateAsync(
        ReviewManifestRow row,
        CancellationToken cancellationToken = default)
    {
        if (!IsApprovedArchivePath(row.SourcePath))
        {
            return new ReviewPreview
            {
                SourceStatus = "Blocked source path outside approved L:\\ archive root."
            };
        }

        var fullPath = Path.GetFullPath(row.SourcePath);
        if (!File.Exists(fullPath))
        {
            return new ReviewPreview
            {
                SourceStatus = "Missing source file."
            };
        }

        var fileInfo = new FileInfo(fullPath);
        if ((fileInfo.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            return new ReviewPreview
            {
                SourceStatus = "Blocked source file is a symlink or junction."
            };
        }

        var bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken);
        var actualHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(actualHash, row.SourceHash, StringComparison.OrdinalIgnoreCase))
        {
            return new ReviewPreview
            {
                SourceStatus = $"Modified source file. Expected {row.SourceHash}; found {actualHash}."
            };
        }

        var website = CreateWebsite(row.Website, _configuration);
        var sourceLocation = ResolveSourceLocation(fullPath, website);
        var sourceRelativePath = sourceLocation.RelativeSourcePath;
        var file = new DiscoveredHtmlFile(sourceRelativePath, fullPath, true, null);
        var loaded = await _htmlLoader.LoadBytesAsync(
            file,
            website,
            bytes,
            _configuration,
            cancellationToken).ConfigureAwait(false);
        var encodingDiagnostics = CreateEncodingDiagnostics(loaded);
        if (!loaded.IsSuccessful || loaded.Document is not IHtmlDocument)
        {
            return new ReviewPreview
            {
                RawHtml = loaded.HtmlText ?? "",
                Diagnostics = string.Join("\n", encodingDiagnostics),
                SourceStatus = "Verified",
                EncodingEvidence = loaded.EncodingEvidence,
                ReplacementCharacterCount = loaded.ReplacementCharacterCount,
                EncodingRequiresReview = loaded.RequiresReview,
                PreviewOnly = true,
                PreviewRequiresReview = true
            };
        }

        var inventory = new WebsiteHtmlFileInventory(
            website,
            new[] { file },
            Array.Empty<HtmlFileDiscoveryDiagnostic>());
        var loadedPages = new[] { loaded };
        var templates = new TemplateDiscoveryService().Discover(inventory, loadedPages);
        return GenerateFromExtractionContext(
            loaded,
            inventory,
            loadedPages,
            templates,
            configuration: _configuration ?? new ExtractorConfiguration(),
            sourceRoot: sourceLocation.SourceRoot,
            encodingDiagnostics: encodingDiagnostics);
    }

    public ReviewPreview GenerateFromExtractionContext(
        HtmlDocumentLoadResult loaded,
        WebsiteHtmlFileInventory inventory,
        IReadOnlyList<HtmlDocumentLoadResult> loadedPages,
        WebsiteTemplateDiscoveryResult templates,
        ExtractorConfiguration configuration,
        string sourceRoot,
        IReadOnlyList<string>? encodingDiagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(loadedPages);
        ArgumentNullException.ThrowIfNull(templates);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRoot);
        if (loaded.Document is not IHtmlDocument)
        {
            throw new InvalidOperationException("Review preview requires a successfully parsed HTML document.");
        }

        var rawHtml = loaded.HtmlText ?? "";
        var pipeline = new PageExtractionPipeline();
        var analysis = pipeline.Analyze(
            loaded,
            inventory,
            loadedPages,
            templates,
            configuration);
        var diagnostics = (encodingDiagnostics ?? CreateEncodingDiagnostics(loaded))
            .Concat(analysis.Diagnostics)
            .Concat(new[]
            {
                $"Preview only: extraction writers are not available in the review preview.",
                $"Content completeness: {analysis.Completeness.Status}.",
                $"Disposition: {analysis.Disposition.Kind} — {analysis.Disposition.Reason}"
            })
            .ToArray();

        if (analysis.Disposition.Kind != PageDispositionDecisionKind.Ready)
        {
            return new ReviewPreview
            {
                RawHtml = rawHtml,
                Diagnostics = string.Join("\n", diagnostics),
                DiagnosticItems = diagnostics,
                SourceStatus = "Verified",
                Disposition = analysis.Disposition.Kind.ToString(),
                DispositionReason = analysis.Disposition.Reason,
                PreviewOnly = true,
                HasAcceptedExtractionPreview = false,
                PreviewRequiresReview = true,
                CompletenessStatus = analysis.Completeness.Status,
                EncodingEvidence = loaded.EncodingEvidence,
                ReplacementCharacterCount = loaded.ReplacementCharacterCount,
                EncodingRequiresReview = loaded.RequiresReview
            };
        }

        var converted = pipeline.Convert(
            loaded,
            analysis,
            sourceRoot,
            configuration.Defaults.PreserveImages,
            configuration.Defaults.MissingImageAction);
        diagnostics = diagnostics
            .Concat(new[]
            {
                $"Removed elements: {converted.Sanitization.RemovedElementCount}",
                $"Removed attributes: {converted.Sanitization.RemovedAttributeCount}",
                $"Removed unsafe URLs: {converted.Sanitization.RemovedUnsafeUrlCount}",
                $"Preserved fallback text: {converted.Sanitization.PreservedFallbackTextCount}"
            })
            .ToArray();

        return new ReviewPreview
        {
            SourceHtml = converted.SelectedContentHtml,
            RawHtml = rawHtml,
            Markdown = converted.Markdown,
            RawMarkdown = converted.Markdown,
            RenderedMarkdownHtml = ReviewMarkdownRenderer.Render(converted.Markdown),
            Diagnostics = string.Join("\n", diagnostics),
            DiagnosticItems = diagnostics,
            LossLedger = converted.LossLedger.ToArray(),
            SourceStatus = "Verified",
            Disposition = analysis.Disposition.Kind.ToString(),
            DispositionReason = analysis.Disposition.Reason,
            PreviewOnly = true,
            HasAcceptedExtractionPreview = true,
            PreviewRequiresReview = analysis.Completeness.Status != "complete",
            CompletenessStatus = analysis.Completeness.Status,
            EncodingEvidence = loaded.EncodingEvidence,
            ReplacementCharacterCount = loaded.ReplacementCharacterCount,
            EncodingRequiresReview = loaded.RequiresReview
        };
    }

    private static IReadOnlyList<string> CreateEncodingDiagnostics(HtmlDocumentLoadResult loaded)
    {
        var diagnostics = new List<string>
        {
            loaded.EncodingEvidence is null
                ? "Encoding evidence: unavailable."
                : $"Encoding: {loaded.EncodingEvidence.EncodingName}; source: {loaded.EncodingEvidence.Source}; " +
                  $"declared: {loaded.EncodingEvidence.DeclaredEncoding ?? "none"}; " +
                  $"configured fallback: {(loaded.EncodingEvidence.UsedFallback ? "yes" : "no")}.",
            $"Replacement characters: {loaded.ReplacementCharacterCount}."
        };
        if (loaded.RequiresReview)
        {
            diagnostics.Add("Encoding requires review.");
        }

        diagnostics.AddRange(loaded.Diagnostics.Select(diagnostic => diagnostic.Message));
        return diagnostics;
    }

    private static DiscoveredWebsite CreateWebsite(
        string websiteName,
        ExtractorConfiguration? configuration)
    {
        var configuredWebsite = configuration?.Websites.FirstOrDefault(website =>
            string.Equals(website.Name, websiteName, StringComparison.OrdinalIgnoreCase) ||
            website.Match.SourceDirectories.Contains(websiteName, StringComparer.OrdinalIgnoreCase) ||
            website.Match.Hostnames.Contains(websiteName, StringComparer.OrdinalIgnoreCase));
        var configuredSourceDirectories = configuredWebsite is null
            ? Enumerable.Empty<string>()
            : configuredWebsite.Match.SourceDirectories.AsEnumerable();
        var sourceDirectories = new[] { websiteName }
            .Concat(configuredSourceDirectories)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        IReadOnlyList<string> hostnames = configuredWebsite is null
            ? Array.Empty<string>()
            : configuredWebsite.Match.Hostnames;

        return new DiscoveredWebsite(
            websiteName,
            hostnames,
            sourceDirectories,
            websiteName,
            "flat-per-site",
            1,
            isProvisional: false,
            isAmbiguous: false,
            configuredWebsite?.Name ?? websiteName,
            Array.Empty<WebsiteDiscoveryEvidence>());
    }

    private static (string SourceRoot, string RelativeSourcePath) ResolveSourceLocation(
        string fullPath,
        DiscoveredWebsite website)
    {
        var sourceDirectories = website.SourceDirectories
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var directory = new DirectoryInfo(Path.GetDirectoryName(fullPath)!);
        while (directory.Parent is not null)
        {
            if (sourceDirectories.Contains(directory.Name))
            {
                var sourceRoot = directory.Parent.FullName;
                return (sourceRoot, Path.GetRelativePath(sourceRoot, fullPath));
            }

            directory = directory.Parent;
        }

        var fallbackRoot = Path.GetDirectoryName(fullPath)!;
        return (fallbackRoot, Path.GetFileName(fullPath));
    }

    public static bool IsApprovedArchivePath(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
            return false;
        var full = Path.GetFullPath(sourcePath);
        return full.StartsWith(@"L:\", StringComparison.OrdinalIgnoreCase) &&
               !full.Contains("..", StringComparison.Ordinal);
    }
}
