using System.Security.Cryptography;
using AngleSharp.Html.Dom;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Html;
using WebsiteMarkdownExtractor.Markdown;

namespace WebsiteMarkdownExtractor.Review;

public sealed class ReviewPreview
{
    public string SourceHtml { get; init; } = "";
    public string RawHtml { get; init; } = "";
    public string Markdown { get; init; } = "";
    public string RawMarkdown { get; init; } = "";
    public string Diagnostics { get; init; } = "";
    public string? SourceStatus { get; init; }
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

        var sourceRelativePath = Path.GetFileName(fullPath);
        var file = new DiscoveredHtmlFile(sourceRelativePath, fullPath, true, null);
        var website = CreateWebsite(row.Website, _configuration);
        var loaded = await _htmlLoader.LoadBytesAsync(
            file,
            website,
            bytes,
            _configuration,
            cancellationToken).ConfigureAwait(false);
        var encodingDiagnostics = CreateEncodingDiagnostics(loaded);
        if (!loaded.IsSuccessful || loaded.Document is not IHtmlDocument document)
        {
            return new ReviewPreview
            {
                RawHtml = loaded.HtmlText ?? "",
                Diagnostics = string.Join("\n", encodingDiagnostics),
                SourceStatus = "Verified",
                EncodingEvidence = loaded.EncodingEvidence,
                ReplacementCharacterCount = loaded.ReplacementCharacterCount,
                EncodingRequiresReview = loaded.RequiresReview
            };
        }

        var rawHtml = loaded.HtmlText ?? "";
        var (cleanDocument, sanitization) = new HtmlCleanupService().Sanitize(document);
        var markdown = new MarkdownConverter().Convert(cleanDocument);

        var renderedHtml = cleanDocument.DocumentElement?.OuterHtml ?? "";
        var diagnostics = string.Join("\n", encodingDiagnostics.Concat(new[]
        {
            $"Removed elements: {sanitization.RemovedElementCount}",
            $"Removed attributes: {sanitization.RemovedAttributeCount}",
            $"Removed unsafe URLs: {sanitization.RemovedUnsafeUrlCount}",
            $"Preserved fallback text: {sanitization.PreservedFallbackTextCount}"
        }));

        return new ReviewPreview
        {
            SourceHtml = renderedHtml,
            RawHtml = rawHtml,
            Markdown = markdown,
            RawMarkdown = markdown,
            Diagnostics = diagnostics,
            SourceStatus = "Verified",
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

    public static bool IsApprovedArchivePath(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
            return false;
        var full = Path.GetFullPath(sourcePath);
        return full.StartsWith(@"L:\", StringComparison.OrdinalIgnoreCase) &&
               !full.Contains("..", StringComparison.Ordinal);
    }
}
