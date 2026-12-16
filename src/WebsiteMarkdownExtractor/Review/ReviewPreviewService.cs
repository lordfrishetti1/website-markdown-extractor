using System.Security.Cryptography;
using AngleSharp.Html.Dom;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Html;
using WebsiteMarkdownExtractor.Markdown;
using WebsiteMarkdownExtractor.Safety;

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
    public string DiagnosticPreviewMarkdown { get; init; } = "";
    public string RenderedDiagnosticPreviewHtml { get; init; } = "";
    public AssetReferenceEvidence[] AssetReferences { get; init; } = Array.Empty<AssetReferenceEvidence>();
    public AssetReferenceEvidence[] SourceAssetReferences { get; init; } = Array.Empty<AssetReferenceEvidence>();
    public string? SourceStatus { get; init; }
    public string? Title { get; init; }
    public string? TitleSource { get; init; }
    public string[] TitleEvidence { get; init; } = Array.Empty<string>();
    public string? Author { get; init; }
    public string? PublicationDate { get; init; }
    public string? ModificationDate { get; init; }
    public string? OriginalDateText { get; init; }
    public string? Category { get; init; }
    public string[] MetadataEvidence { get; init; } = Array.Empty<string>();
    public string? ClassificationKind { get; init; }
    public string? Disposition { get; init; }
    public string? DispositionReason { get; init; }
    public bool PreviewOnly { get; init; } = true;
    public bool DiagnosticOnly { get; init; } = true;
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
        if (sourceLocation is null)
        {
            return new ReviewPreview
            {
                Diagnostics = "Verified source file does not belong to a configured website source directory.",
                DiagnosticItems = new[]
                {
                    "Verified source file does not belong to a configured website source directory."
                },
                SourceStatus = "Verified",
                PreviewOnly = true,
                PreviewRequiresReview = true
            };
        }

        var (sourceRoot, _) = sourceLocation.Value;
        var collection = new CollectionDiscoveryResult(
            sourceRoot,
            new[] { website },
            Array.Empty<WebsiteDiscoveryDiagnostic>());
        var discovery = new HtmlFileDiscoveryService().Discover(collection);
        var inventory = discovery.Websites.SingleOrDefault();
        if (inventory is null || discovery.Diagnostics.Any(item => item.IsError))
        {
            var diagnostics = discovery.Diagnostics.Select(item => item.Message).ToArray();
            return new ReviewPreview
            {
                Diagnostics = string.Join("\n", diagnostics),
                DiagnosticItems = diagnostics,
                SourceStatus = "Verified",
                PreviewOnly = true,
                PreviewRequiresReview = true
            };
        }

        var file = inventory.HtmlFiles.FirstOrDefault(item =>
            string.Equals(
                Path.GetFullPath(item.AbsolutePath),
                fullPath,
                OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal));
        if (file is null)
        {
            return new ReviewPreview
            {
                Diagnostics = "Verified source file was not found in its discovered website inventory.",
                DiagnosticItems = new[]
                {
                    "Verified source file was not found in its discovered website inventory."
                },
                SourceStatus = "Verified",
                PreviewOnly = true,
                PreviewRequiresReview = true
            };
        }

        var sourceRelativePath = file.SourceRelativePath;
        var loadedPages = new List<HtmlDocumentLoadResult>(inventory.HtmlFiles.Count);
        foreach (var websiteFile in inventory.HtmlFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var loadedPage = string.Equals(
                    Path.GetFullPath(websiteFile.AbsolutePath),
                    fullPath,
                    OperatingSystem.IsWindows()
                        ? StringComparison.OrdinalIgnoreCase
                        : StringComparison.Ordinal)
                ? await _htmlLoader.LoadBytesAsync(
                    websiteFile,
                    website,
                    bytes,
                    _configuration,
                    cancellationToken).ConfigureAwait(false)
                : await _htmlLoader.LoadAsync(
                    websiteFile,
                    website,
                    _configuration,
                    cancellationToken).ConfigureAwait(false);
            loadedPages.Add(loadedPage);
        }

        var loaded = loadedPages.FirstOrDefault(page =>
            string.Equals(page.SourceRelativePath, sourceRelativePath,
                OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal));
        if (loaded is null)
        {
            throw new InvalidOperationException(
                "The verified source page was not loaded from its discovered website inventory.");
        }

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

        var templates = new TemplateDiscoveryService().Discover(inventory, loadedPages);
        var templateDiagnostics = new[]
            {
                $"Website template context: {inventory.HtmlFiles.Count} discovered HTML page(s); " +
                $"{templates.Templates.Count} recurring template(s)."
            }
            .Concat(templates.Diagnostics
                .Select(item => $"{item.SourceRelativePath ?? "website"}: {item.Message}"))
            .ToArray();
        return GenerateFromExtractionContext(
            loaded,
            inventory,
            loadedPages,
            templates,
            configuration: _configuration ?? new ExtractorConfiguration(),
            sourceRoot: sourceRoot,
            encodingDiagnostics: encodingDiagnostics,
            additionalDiagnostics: templateDiagnostics,
            contextRequiresReview: templates.Diagnostics.Any(item => item.RequiresReview));
    }

    public ReviewPreview GenerateFromExtractionContext(
        HtmlDocumentLoadResult loaded,
        WebsiteHtmlFileInventory inventory,
        IReadOnlyList<HtmlDocumentLoadResult> loadedPages,
        WebsiteTemplateDiscoveryResult templates,
        ExtractorConfiguration configuration,
        string sourceRoot,
        IReadOnlyList<string>? encodingDiagnostics = null,
        IReadOnlyList<string>? additionalDiagnostics = null,
        bool contextRequiresReview = false)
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
        var sourceAssetReferences = GetSourceAssetReferences(loaded, sourceRoot);
        var classificationEvidence = analysis.Classification.Evidence
            .Select(evidence =>
                $"Classification evidence: {evidence.Category}/{evidence.Signal}: {evidence.Description}");
        var diagnostics = (encodingDiagnostics ?? CreateEncodingDiagnostics(loaded))
            .Concat(analysis.Diagnostics)
            .Concat(classificationEvidence)
            .Concat(additionalDiagnostics ?? Array.Empty<string>())
            .Concat(CreateAssetDiagnostics("Source asset", sourceAssetReferences))
            .Concat(new[]
            {
                $"Preview only: extraction writers are not available in the review preview.",
                $"Content completeness: {analysis.Completeness.Status}.",
                $"Disposition: {analysis.Disposition.Kind} — {analysis.Disposition.Reason}"
            })
            .ToArray();

        if (analysis.Disposition.Kind != PageDispositionDecisionKind.Ready)
        {
            var questionnaire = new QuestionnaireContentReconstructionService()
                .Reconstruct((IHtmlDocument)loaded.Document);
            if (questionnaire is not null)
            {
                diagnostics = diagnostics
                    .Append(
                        $"Diagnostic questionnaire reconstruction: {questionnaire.QuestionCount} question(s), " +
                        $"{questionnaire.ChoiceCount} choice(s); no response or correct answer was inferred.")
                    .ToArray();
            }

            return new ReviewPreview
            {
                RawHtml = rawHtml,
                DiagnosticPreviewMarkdown = questionnaire?.Markdown ?? "",
                RenderedDiagnosticPreviewHtml = questionnaire is null
                    ? ""
                    : ReviewMarkdownRenderer.Render(questionnaire.Markdown),
                Diagnostics = string.Join("\n", diagnostics),
                DiagnosticItems = diagnostics,
                SourceAssetReferences = sourceAssetReferences,
                SourceStatus = "Verified",
                Title = analysis.Title.Title,
                TitleSource = analysis.Title.Source.ToString(),
                TitleEvidence = analysis.Title.Evidence
                    .Select(item => $"{item.Source}: {item.Description}")
                    .ToArray(),
                Author = analysis.Metadata.Author,
                PublicationDate = analysis.Metadata.PublicationDate,
                ModificationDate = analysis.Metadata.ModificationDate,
                OriginalDateText = analysis.Metadata.OriginalDateText,
                Category = analysis.Metadata.Category,
                MetadataEvidence = analysis.Metadata.Evidence
                    .Select(item => $"{item.Category}/{item.Signal}/{item.Confidence}: {item.Description}")
                    .ToArray(),
                ClassificationKind = analysis.Classification.Kind.ToString(),
                Disposition = analysis.Disposition.Kind.ToString(),
                DispositionReason = analysis.Disposition.Reason,
                PreviewOnly = true,
                DiagnosticOnly = true,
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
            .Concat(converted.Sanitization.Decisions.Select(decision =>
                $"Sanitization decision: {decision.Category}/{decision.Signal}: {decision.Description}"))
            .Concat(CreateAssetDiagnostics("Preview asset", converted.AssetReferences))
            .ToArray();
        var sanitizationLossCount = GetLossCount(
            converted.LossLedger,
            "sanitization-omitted-word-count:");
        var converterLossCount = GetLossCount(
            converted.LossLedger,
            "converter-omitted-word-count:");
        var conversionLossRequiresReview = sanitizationLossCount > 0 || converterLossCount > 0;
        if (conversionLossRequiresReview)
        {
            diagnostics = diagnostics
                .Append(
                    $"Retention ledger found {sanitizationLossCount} word occurrence(s) missing after sanitization and " +
                    $"{converterLossCount} after conversion; manual review is required.")
                .ToArray();
        }
        var assetRequiresReview = converted.AssetReferences.Any(asset =>
            asset.Status is AssetReferenceStatus.LocalMissing or AssetReferenceStatus.Malformed);
        if (assetRequiresReview)
        {
            diagnostics = diagnostics
                .Append("Missing or malformed image assets require review.")
                .ToArray();
        }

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
            AssetReferences = converted.AssetReferences.ToArray(),
            SourceAssetReferences = sourceAssetReferences,
            SourceStatus = "Verified",
            Title = analysis.Title.Title,
            TitleSource = analysis.Title.Source.ToString(),
            TitleEvidence = analysis.Title.Evidence
                .Select(item => $"{item.Source}: {item.Description}")
                .ToArray(),
            Author = analysis.Metadata.Author,
            PublicationDate = analysis.Metadata.PublicationDate,
            ModificationDate = analysis.Metadata.ModificationDate,
            OriginalDateText = analysis.Metadata.OriginalDateText,
            Category = analysis.Metadata.Category,
            MetadataEvidence = analysis.Metadata.Evidence
                .Select(item => $"{item.Category}/{item.Signal}/{item.Confidence}: {item.Description}")
                .ToArray(),
            ClassificationKind = analysis.Classification.Kind.ToString(),
            Disposition = analysis.Disposition.Kind.ToString(),
            DispositionReason = analysis.Disposition.Reason,
            PreviewOnly = true,
            DiagnosticOnly = false,
            HasAcceptedExtractionPreview = true,
            PreviewRequiresReview = analysis.Completeness.Status != "complete" ||
                                    contextRequiresReview ||
                                    loaded.RequiresReview ||
                                    analysis.Metadata.HasArticleHeaderConflict ||
                                    conversionLossRequiresReview ||
                                    assetRequiresReview,
            CompletenessStatus = analysis.Completeness.Status,
            EncodingEvidence = loaded.EncodingEvidence,
            ReplacementCharacterCount = loaded.ReplacementCharacterCount,
            EncodingRequiresReview = loaded.RequiresReview
        };
    }

    private static AssetReferenceEvidence[] GetSourceAssetReferences(
        HtmlDocumentLoadResult loaded,
        string sourceRoot)
    {
        if (loaded.Document is not IHtmlDocument document ||
            string.IsNullOrWhiteSpace(loaded.AbsoluteSourcePath))
        {
            return Array.Empty<AssetReferenceEvidence>();
        }

        var resolver = new AssetReferenceResolver();
        return resolver.Resolve(document, new AssetResolutionContext
        {
            SourceRoot = sourceRoot,
            SourceHtmlPath = loaded.AbsoluteSourcePath
        }).ToArray();
    }

    private static string[] CreateAssetDiagnostics(
        string scope,
        IEnumerable<AssetReferenceEvidence> assetReferences)
    {
        var diagnostics = assetReferences
            .GroupBy(asset => asset.ToDiagnosticString(), StringComparer.Ordinal)
            .Select(group =>
                $"{scope}: {group.Key}" +
                (group.Count() > 1 ? $" (repeated {group.Count()} times)" : ""))
            .ToArray();
        return diagnostics.Length == 0
            ? new[] { $"{scope}: no image references found." }
            : diagnostics;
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

    private static int GetLossCount(IEnumerable<string> lossLedger, string prefix)
    {
        var entry = lossLedger.FirstOrDefault(item =>
            item.StartsWith(prefix, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"Required retention ledger entry '{prefix}' is missing.");
        if (!int.TryParse(entry[prefix.Length..], out var count))
        {
            throw new InvalidOperationException($"Retention ledger entry '{prefix}' is invalid.");
        }

        return count;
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

    private static (string SourceRoot, string RelativeSourcePath)? ResolveSourceLocation(
        string fullPath,
        DiscoveredWebsite website)
    {
        var sourceDirectories = website.SourceDirectories
            .Select(path => path.Replace('/', Path.DirectorySeparatorChar)
                .Trim(Path.DirectorySeparatorChar))
            .Where(path => path.Length > 0)
            .ToArray();
        for (var directory = new DirectoryInfo(Path.GetDirectoryName(fullPath)!);
             directory is not null;
             directory = directory.Parent)
        {
            var relativePath = Path.GetRelativePath(directory.FullName, fullPath);
            foreach (var sourceDirectory in sourceDirectories)
            {
                if (relativePath.StartsWith(
                        sourceDirectory + Path.DirectorySeparatorChar,
                        OperatingSystem.IsWindows()
                            ? StringComparison.OrdinalIgnoreCase
                            : StringComparison.Ordinal))
                {
                    return (directory.FullName, relativePath);
                }
            }
        }

        return null;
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
