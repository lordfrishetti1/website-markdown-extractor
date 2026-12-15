using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Html;
using WebsiteMarkdownExtractor.Manifests;
using WebsiteMarkdownExtractor.Markdown;
using WebsiteMarkdownExtractor.Naming;
using WebsiteMarkdownExtractor.Reporting;
using WebsiteMarkdownExtractor.Reruns;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Commands;

public sealed class ExtractCommand
{
    public async Task<int> RunAsync(
        string[] args,
        TextWriter standardOutput,
        TextWriter standardError,
        CancellationToken cancellationToken = default)
    {
        if (args.Length != 6 ||
            !string.Equals(args[0], "--source", StringComparison.Ordinal) ||
            !string.Equals(args[2], "--output", StringComparison.Ordinal) ||
            !string.Equals(args[4], "--config", StringComparison.Ordinal))
        {
            standardError.WriteLine(
                "Usage: WebsiteMarkdownExtractor extract --source <path> --output <path> --config <path>");
            return 2;
        }

        var sourceArgument = args[1];
        var outputArgument = args[3];
        var configArgument = args[5];

        try
        {
            if (!Directory.Exists(sourceArgument))
            {
                standardError.WriteLine($"Source root must exist and be a directory: {sourceArgument}");
                return 1;
            }

            var sourceRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceArgument));
            var configuration = new YamlConfigurationLoader().Load(configArgument);
            var validation = new ConfigurationValidator().Validate(configuration, configArgument);
            if (!validation.IsValid)
            {
                foreach (var diagnostic in validation.Errors)
                    standardError.WriteLine(diagnostic);
                return 1;
            }

            var pathSafety = new PathSafetyValidator(sourceRoot, outputArgument);
            var collection = new WebsiteDiscoveryService().Discover(pathSafety.SourceRoot, configuration);
            if (!collection.IsValid)
            {
                DiscoveryReportService.Publish(collection, null, pathSafety, standardOutput, standardError);
                foreach (var message in DiscoveryReportService.Distinct(
                             collection.Diagnostics.Where(item => item.IsError).Select(item => item.Message)))
                    standardError.WriteLine(message);
                return 1;
            }

            var fileDiscovery = new HtmlFileDiscoveryService().Discover(collection, pathSafety);
            DiscoveryReportService.Publish(collection, fileDiscovery, pathSafety, standardOutput, standardError);
            if (fileDiscovery.HasFatalErrors)
            {
                foreach (var message in DiscoveryReportService.Distinct(
                             fileDiscovery.Diagnostics.Where(item => item.IsError).Select(item => item.Message)))
                    standardError.WriteLine(message);
                return 1;
            }

            foreach (var message in DiscoveryReportService.Distinct(
                         fileDiscovery.FailedWebsites.SelectMany(item => item.Diagnostics)
                             .Where(item => item.IsError).Select(item => item.Message)))
                standardError.WriteLine(message);
            DiscoveryReportService.WritePartitionSummary(fileDiscovery, standardOutput);
            if (fileDiscovery.ProcessableWebsites.Count == 0)
            {
                standardError.WriteLine(
                    "Zero-output: no website could be processed. " +
                    $"{fileDiscovery.WithheldWebsites.Count} website(s) are withheld pending boundary review and " +
                    $"{fileDiscovery.FailedWebsites.Count} failed during discovery. " +
                    $"See {DiscoveryReport.FileName} in the output directory.");
                return 1;
            }

            var configFingerprint = FingerprintHelper.ComputeFullFingerprint(
                await File.ReadAllBytesAsync(configArgument, cancellationToken));
            var collectionWebsiteEntries = new List<CollectionManifestWebsiteEntry>();
            var successfulWrites = 0;
            var failedPages = 0;
            var skippedPages = 0;
            var reviewPages = 0;

            foreach (var inventory in fileDiscovery.ProcessableWebsites
                         .OrderBy(item => item.Website.Name, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(item => item.Website.Name, StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var loadedPages = await LoadPagesAsync(inventory, configuration, cancellationToken);
                var templates = new TemplateDiscoveryService().Discover(inventory, loadedPages);
                var existingManifest = ReadPerSiteManifest(pathSafety, inventory.Website);
                var existingPages = existingManifest?.Pages
                    .ToDictionary(page => page.SourceHtml, StringComparer.OrdinalIgnoreCase)
                    ?? new Dictionary<string, PerSiteManifestPageEntry>(StringComparer.OrdinalIgnoreCase);

                var namingEntries = new List<PageNamingEntry>();
                var plannedPages = new Dictionary<string, PlannedPage>(StringComparer.OrdinalIgnoreCase);

                foreach (var page in loadedPages
                             .Where(page => page.Document is not null && page.IsSuccessful)
                             .OrderBy(page => page.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(page => page.SourceRelativePath, StringComparer.Ordinal))
                {
                    var template = templates.Templates.FirstOrDefault(item =>
                        item.PagePaths.Contains(
                            page.SourceRelativePath,
                            OperatingSystem.IsWindows()
                                ? StringComparer.OrdinalIgnoreCase
                                : StringComparer.Ordinal));
                    var pageConfig = new PageConfigurationResolver().Resolve(
                        configuration,
                        new PageMatchContext
                        {
                            WebsiteName = inventory.Website.Name,
                            SourceDirectory = inventory.Website.SourceDirectory,
                            RelativeSourcePath = page.SourceRelativePath,
                            TemplateId = template?.TemplateId,
                            Document = page.Document
                        });
                    var candidates = new ContentCandidateScoringService()
                        .Select(page.Document!, pageConfig, template);
                    var classification = new ErrorPageClassifier().Classify(
                        page.SourceRelativePath,
                        page.Document,
                        configuration,
                        candidates,
                        page.Diagnostics
                            .Select(diagnostic => new HtmlDecodingDiagnostic(
                                diagnostic.Message,
                                diagnostic.IsError,
                                diagnostic.RequiresReview))
                            .ToArray(),
                        template);
                    var title = new PageTitleDetectionService().Detect(
                        templates,
                        loadedPages,
                        page,
                        classification,
                        candidates,
                        pageConfig);

                    var titleText = title.Title ?? "document";
                    var sanitized = new FilenameSanitizer().SanitizeFilename(titleText);
                    namingEntries.Add(new PageNamingEntry
                    {
                        SourceSite = inventory.Website.Name,
                        SourceHtml = page.SourceRelativePath,
                        Title = titleText,
                        SanitizedBaseName = Path.GetFileNameWithoutExtension(sanitized),
                        MeaningfulPathComponents = MeaningfulComponents(page.SourceRelativePath)
                    });
                    plannedPages[page.SourceRelativePath] = new PlannedPage(
                        pageConfig,
                        candidates,
                        classification,
                        title,
                        template);
                }

                var detector = new CollisionDetector();
                var namingPlan = new NamingPlanner(
                    detector,
                    new CollisionResolver(detector, new FilenameSanitizer()))
                    .CreateNamingPlan(
                        inventory.Website.Name,
                        namingEntries,
                        ReadEstablishedNames(existingManifest));

                var siteEntries = new List<PerSiteManifestPageEntry>();
                var reportEntries = new List<PageReportEntry>();

                foreach (var page in loadedPages
                             .OrderBy(page => page.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(page => page.SourceRelativePath, StringComparer.Ordinal))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var namingEntry = namingPlan.GetEntry(page.SourceRelativePath);
                    existingPages.TryGetValue(page.SourceRelativePath, out var existingEntry);

                    if (namingEntry is null)
                    {
                        reviewPages++;
                        var entry = StatusEntry(
                            inventory.Website.Name,
                            page.SourceRelativePath,
                            "needs-review",
                            "document",
                            "document",
                            "",
                            null,
                            null,
                            "Naming plan could not assign a safe filename.");
                        siteEntries.Add(entry);
                        reportEntries.Add(ReportEntry(entry));
                        continue;
                    }

                    var finalName = namingEntry.FinalBaseName!;
                    var relativeOutputPath =
                        $"{inventory.Website.OutputDirectoryName}/{finalName}.md";
                    var destination = Path.Combine(
                        pathSafety.OutputRoot,
                        relativeOutputPath.Replace('/', Path.DirectorySeparatorChar));
                    var sourceBytes = await ReadSourceAsync(
                        FindAbsolutePath(inventory, page.SourceRelativePath),
                        cancellationToken);
                    var sourceFingerprint = sourceBytes is null
                        ? null
                        : FingerprintHelper.ComputeFullFingerprint(sourceBytes);

                    var ownershipStatus = OutputOwnershipStatus.NewOutput;
                    if (File.Exists(destination))
                    {
                        var ownership = new OutputOwnershipVerifier(pathSafety).Verify(
                            destination,
                            existingEntry,
                            inventory.Website.Name,
                            page.SourceRelativePath,
                            relativeOutputPath);
                        ownershipStatus = ownership.Status;
                        if (!ownership.IsSafeToWrite &&
                            ownership.Status != OutputOwnershipStatus.OutputFingerprintMismatch)
                        {
                            reviewPages++;
                            var conflict = StatusEntry(
                                inventory.Website.Name,
                                page.SourceRelativePath,
                                "needs-review",
                                namingEntry.Title,
                                finalName,
                                relativeOutputPath,
                                sourceFingerprint,
                                existingEntry?.OutputFingerprint,
                                ownership.Message);
                            siteEntries.Add(conflict);
                            reportEntries.Add(ReportEntry(conflict));
                            continue;
                        }
                    }

                    if (!plannedPages.TryGetValue(page.SourceRelativePath, out var planned))
                    {
                        failedPages++;
                        var failed = StatusEntry(
                            inventory.Website.Name,
                            page.SourceRelativePath,
                            "failed",
                            namingEntry.Title,
                            finalName,
                            relativeOutputPath,
                            sourceFingerprint,
                            null,
                            "Page could not be parsed or classified.");
                        siteEntries.Add(failed);
                        reportEntries.Add(ReportEntry(failed));
                        continue;
                    }

                    var disposition = new PageDispositionDecisionService().Decide(
                        planned.Candidates,
                        planned.Classification);

                    if (disposition.Kind == PageDispositionDecisionKind.Rejected)
                    {
                        skippedPages++;
                        var skipped = StatusEntry(
                            inventory.Website.Name,
                            page.SourceRelativePath,
                            disposition.ReportStatus,
                            namingEntry.Title,
                            finalName,
                            relativeOutputPath,
                            sourceFingerprint,
                            null,
                            disposition.Reason);
                        skipped.MeaningfulCharacterCount = 0;
                        skipped.MeaningfulWordCount = 0;
                        skipped.ErrorPageStatus =
                            $"{planned.Classification.Kind}/{planned.Classification.Confidence}";
                        siteEntries.Add(skipped);
                        reportEntries.Add(ReportEntry(skipped));
                        continue;
                    }

                    if (disposition.Kind == PageDispositionDecisionKind.Skipped)
                    {
                        skippedPages++;
                        var skipped = StatusEntry(
                            inventory.Website.Name,
                            page.SourceRelativePath,
                            disposition.ReportStatus,
                            namingEntry.Title,
                            finalName,
                            relativeOutputPath,
                            sourceFingerprint,
                            existingEntry?.OutputFingerprint,
                            disposition.Reason);
                        siteEntries.Add(skipped);
                        reportEntries.Add(ReportEntry(skipped));
                        continue;
                    }

                    if (disposition.Kind == PageDispositionDecisionKind.NeedsReview)
                    {
                        reviewPages++;
                        var review = StatusEntry(
                            inventory.Website.Name,
                            page.SourceRelativePath,
                            disposition.ReportStatus,
                            namingEntry.Title,
                            finalName,
                            relativeOutputPath,
                            sourceFingerprint,
                            existingEntry?.OutputFingerprint,
                            disposition.Reason);
                        review.TitleSource = planned.Title.Source.ToString();
                        review.TemplateId = planned.Template?.TemplateId;
                        review.ExtractionConfidence = planned.Candidates.Confidence;
                        review.ExtractionMethod = GetExtractionMethod(planned.Candidates);
                        review.ErrorPageStatus =
                            $"{planned.Classification.Kind}/{planned.Classification.Confidence}";
                        siteEntries.Add(review);
                        reportEntries.Add(ReportEntry(review));
                        continue;
                    }

                    var rerun = new RerunPlanner().Plan(new RerunInputs(
                        sourceBytes is not null,
                        sourceFingerprint,
                        existingEntry?.SourceFingerprint,
                        existingEntry?.OutputFingerprint,
                        configuration.Defaults.PreserveEstablishedNames,
                        configuration.Defaults.DeleteMissingOutputs,
                        configuration.Defaults.RerunPolicy,
                        configuration.Defaults.ModifiedOutputAction,
                        configuration.Defaults.MissingSourceAction,
                        ownershipStatus,
                        File.Exists(destination)));

                    if (!rerun.ShouldWrite)
                    {
                        if (rerun.Action == RerunAction.RequiresReview)
                            reviewPages++;
                        else
                            skippedPages++;
                        var unchanged = existingEntry ?? StatusEntry(
                            inventory.Website.Name,
                            page.SourceRelativePath,
                            rerun.ReportCode,
                            namingEntry.Title,
                            finalName,
                            relativeOutputPath,
                            sourceFingerprint,
                            existingEntry?.OutputFingerprint,
                            rerun.Reason);
                        siteEntries.Add(unchanged);
                        reportEntries.Add(ReportEntry(unchanged));
                        continue;
                    }

                    try
                    {
                        var markdown = ConvertToMarkdown(page, planned);
                        var bodyFingerprint = FingerprintHelper.ComputeFullFingerprint(markdown);
                        var provenance = new ProvenanceSource
                        {
                            SourceSite = inventory.Website.Name,
                            SourceHtml = page.SourceRelativePath,
                            Title = planned.Title.Title ?? namingEntry.Title,
                            ContentSelector = planned.Candidates.SelectedCandidates
                                .Select(candidate => candidate.MatchedSelector)
                                .FirstOrDefault(selector => !string.IsNullOrWhiteSpace(selector)),
                            TemplateId = planned.Template?.TemplateId,
                            ExtractionConfidence = planned.Candidates.Confidence
                        };
                        var content = FrontmatterWriter.GenerateFrontmatter(
                            provenance,
                            bodyFingerprint) + markdown;
                        var write = new AtomicOutputWriter(pathSafety)
                            .WriteUtf8Text(destination, content);

                        var success = StatusEntry(
                            inventory.Website.Name,
                            page.SourceRelativePath,
                            "converted",
                            provenance.Title,
                            finalName,
                            relativeOutputPath,
                            sourceFingerprint,
                            bodyFingerprint,
                            null);
                        success.ProcessedAt = DateTime.UtcNow;
                        success.TitleSource = planned.Title.Source.ToString();
                        success.MatchedProfile =
                            planned.PageConfiguration.Profile.ContentSelectors.Source;
                        success.TemplateId = planned.Template?.TemplateId;
                        success.ContentSelector = provenance.ContentSelector;
                        success.ExtractionConfidence = planned.Candidates.Confidence;
                        success.CollisionGroupId = namingEntry.CollisionGroupId;
                        success.CollisionResolutionMethod =
                            namingEntry.ResolutionMethod?.ToString();
                        success.PreferredFilename = namingEntry.SanitizedBaseName;
                        success.MeaningfulCharacterCount =
                            GetMeaningfulCharacterCount(page, planned.Candidates);
                        success.MeaningfulWordCount =
                            GetMeaningfulWordCount(page, planned.Candidates);
                        success.LinkDensity =
                            GetLinkDensity(page, planned.Candidates);
                        success.ExtractionMethod =
                            GetExtractionMethod(planned.Candidates);
                        success.ErrorPageStatus =
                            $"{planned.Classification.Kind}/{planned.Classification.Confidence}";

                        siteEntries.Add(success);
                        reportEntries.Add(ReportEntry(success));
                        successfulWrites++;
                        standardOutput.WriteLine($"Write completed: {write.DestinationPath}");
                    }
                    catch (Exception exception) when (
                        exception is not PathSafetyException &&
                        exception is not OutOfMemoryException)
                    {
                        failedPages++;
                        var failed = StatusEntry(
                            inventory.Website.Name,
                            page.SourceRelativePath,
                            "failed",
                            namingEntry.Title,
                            finalName,
                            relativeOutputPath,
                            sourceFingerprint,
                            null,
                            exception.Message);
                        siteEntries.Add(failed);
                        reportEntries.Add(ReportEntry(failed));
                    }
                }

                foreach (var missing in existingPages.Values
                             .Where(entry => !loadedPages.Any(page =>
                                 string.Equals(page.SourceRelativePath, entry.SourceHtml,
                                     StringComparison.OrdinalIgnoreCase)))
                             .OrderBy(entry => entry.SourceHtml, StringComparer.OrdinalIgnoreCase))
                {
                    var missingEntry = StatusEntry(
                        inventory.Website.Name,
                        missing.SourceHtml,
                        "source-missing",
                        missing.Title ?? "document",
                        missing.FinalFilename,
                        missing.RelativeOutputPath,
                        missing.SourceFingerprint,
                        missing.OutputFingerprint,
                        "SOURCE-MISSING: existing Markdown is preserved.");
                    siteEntries.Add(missingEntry);
                    reportEntries.Add(ReportEntry(missingEntry));
                }

                var perSiteStatus = PerSiteStatus(siteEntries);
                var perSiteManifest = ManifestBuilder.CreatePerSiteManifest(
                    inventory.Website.Name,
                    pathSafety.SourceRoot,
                    inventory.Website.OutputDirectoryName,
                    "1",
                    "1.0",
                    siteEntries,
                    configFingerprint,
                    perSiteStatus);
                var validationResult = ManifestBuilder.ValidatePerSiteManifest(perSiteManifest);
                if (!validationResult.IsValid)
                    throw new GlobalSafetyException(
                        $"Per-site manifest became unsafe: {string.Join("; ", validationResult.Errors)}");

                new AtomicOutputWriter(pathSafety).WriteUtf8Text(
                    Path.Combine(pathSafety.OutputRoot,
                        inventory.Website.OutputDirectoryName,
                        ".extractor",
                        "manifest.json"),
                    ManifestSerializer.SerializePerSiteManifest(perSiteManifest));

                new ReportWriter(pathSafety).WriteConversionReport(
                    Path.Combine(pathSafety.OutputRoot, inventory.Website.OutputDirectoryName),
                    new ConversionReport
                    {
                        ReportVersion = "1",
                        ProcessingMode = "extract",
                        SourceSite = inventory.Website.Name,
                        OutputDirectory = inventory.Website.OutputDirectoryName,
                        Pages = reportEntries,
                        Totals = ReportTotals(reportEntries)
                    });

                collectionWebsiteEntries.Add(new CollectionManifestWebsiteEntry
                {
                    SourceSite = inventory.Website.Name,
                    Hostnames = inventory.Website.Hostnames,
                    SourceDirectories = inventory.Website.SourceDirectories,
                    OutputDirectory = inventory.Website.OutputDirectoryName,
                    OutputMode = inventory.Website.OutputMode,
                    ManifestPath =
                        $"{inventory.Website.OutputDirectoryName}/.extractor/manifest.json",
                    DiscoveryConfidence = inventory.Website.Confidence,
                    IsProvisional = inventory.Website.IsProvisional,
                    IsAmbiguous = inventory.Website.IsAmbiguous,
                    ConfiguredWebsiteName = inventory.Website.ConfiguredWebsiteName,
                    DiscoveryEvidence = inventory.Website.Evidence
                        .Select(evidence => new ManifestDiscoveryEvidence(
                            evidence.Type.ToString(),
                            evidence.Detail,
                            evidence.SourceRelativePath))
                        .ToArray(),
                    DiscoveredFiles = inventory.HtmlFiles.Count,
                    ProcessedFiles = siteEntries.Count(entry =>
                        entry.Status == ProcessingStatus.Success),
                    GeneratedMarkdownFiles = siteEntries.Count(entry =>
                        entry.Status == ProcessingStatus.Success),
                    Status = perSiteStatus,
                    Warnings = perSiteManifest.Warnings
                });
            }

            var collectionStatus = CollectionStatus(collectionWebsiteEntries);
            var collectionManifest = ManifestBuilder.CreateCollectionManifest(
                pathSafety.SourceRoot,
                pathSafety.OutputRoot,
                "1",
                "1.0",
                collectionWebsiteEntries,
                collectionStatus);
            if (!ManifestBuilder.ValidateCollectionManifest(collectionManifest).IsValid)
                throw new GlobalSafetyException("Collection manifest became unsafe.");

            new AtomicOutputWriter(pathSafety).WriteUtf8Text(
                Path.Combine(pathSafety.OutputRoot, ".extractor", "collection-manifest.json"),
                ManifestSerializer.SerializeCollectionManifest(collectionManifest));
            var collectionReportResult = new ReportWriter(pathSafety).WriteCollectionReport(
                pathSafety.OutputRoot,
                new CollectionReport
                {
                    ReportVersion = "1",
                    ProcessingMode = "extract",
                    Websites = collectionWebsiteEntries.Select(entry => entry.SourceSite).ToArray(),
                    Pages = Array.Empty<PageReportEntry>(),
                    Totals = new Dictionary<string, int>
                    {
                        ["websites"] = collectionWebsiteEntries.Count,
                        ["converted"] = successfulWrites,
                        ["failed"] = failedPages,
                        ["skipped"] = skippedPages,
                        ["review"] = reviewPages
                    }
                });
            standardOutput.WriteLine(
                $"Collection report: {collectionReportResult.Paths["json"]}");
            standardOutput.WriteLine(
                $"Completed writes: {successfulWrites}; failed: {failedPages}; skipped: {skippedPages}; review: {reviewPages}");
            DiscoveryReportService.Publish(
                collection,
                fileDiscovery,
                pathSafety,
                TextWriter.Null,
                standardError,
                new ProcessingOutcome("extract", successfulWrites, failedPages));
            if (successfulWrites == 0)
            {
                standardOutput.WriteLine(
                    "Zero-output: no Markdown files were written. " +
                    $"{reviewPages} page(s) require review, {skippedPages} were skipped/unchanged, {failedPages} failed. " +
                    $"See {DiscoveryReport.FileName} and the conversion reports.");
            }

            return 0;
        }
        catch (OperationCanceledException)
        {
            standardError.WriteLine("Extraction was cancelled.");
            return 4;
        }
        catch (ConfigurationLoadException exception)
        {
            standardError.WriteLine(new ConfigurationDiagnostic(
                exception.SourceName,
                exception.Section,
                exception.Property,
                exception.Message));
            return 1;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
            PathSafetyException or GlobalSafetyException)
        {
            standardError.WriteLine($"Extraction stopped safely: {exception.Message}");
            return 1;
        }
    }

    private sealed record PlannedPage(
        PageConfigurationResolution PageConfiguration,
        ContentCandidateSelectionResult Candidates,
        ErrorPageClassificationResult Classification,
        PageTitleDetectionResult Title,
        DiscoveredTemplate? Template);

    private static async Task<IReadOnlyList<HtmlDocumentLoadResult>> LoadPagesAsync(
        WebsiteHtmlFileInventory inventory,
        ExtractorConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var loader = new HtmlDocumentLoader();
        var pages = new List<HtmlDocumentLoadResult>();
        foreach (var file in inventory.HtmlFiles
                     .OrderBy(file => file.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(file => file.SourceRelativePath, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            pages.Add(await loader.LoadAsync(
                file,
                inventory.Website,
                configuration,
                cancellationToken));
        }
        return pages;
    }

    private static async Task<byte[]?> ReadSourceAsync(
        string? absolutePath,
        CancellationToken cancellationToken)
    {
        if (absolutePath is null || !File.Exists(absolutePath))
            return null;
        return await File.ReadAllBytesAsync(absolutePath, cancellationToken);
    }

    private static string? FindAbsolutePath(
        WebsiteHtmlFileInventory inventory,
        string sourceRelativePath)
    {
        return inventory.HtmlFiles.FirstOrDefault(file =>
            string.Equals(file.SourceRelativePath, sourceRelativePath,
                OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal))?.AbsolutePath;
    }

    private static IReadOnlyList<string> MeaningfulComponents(string sourceRelativePath)
    {
        var directory = Path.GetDirectoryName(
            sourceRelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(directory))
            return Array.Empty<string>();
        return directory.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries)
            .Reverse()
            .ToArray();
    }

    private static IDictionary<string, string> ReadEstablishedNames(
        PerSiteManifest? manifest)
    {
        if (manifest is null)
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        return manifest.Pages
            .Where(page => !string.IsNullOrWhiteSpace(page.SourceHtml) &&
                           !string.IsNullOrWhiteSpace(page.FinalFilename))
            .GroupBy(page => page.SourceHtml, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.First().FinalFilename,
                StringComparer.OrdinalIgnoreCase);
    }

    private static PerSiteManifest? ReadPerSiteManifest(
        PathSafetyValidator pathSafety,
        DiscoveredWebsite website)
    {
        var manifestPath = Path.Combine(
            pathSafety.OutputRoot,
            website.OutputDirectoryName,
            ".extractor",
            "manifest.json");
        if (!File.Exists(manifestPath))
            return null;
        try
        {
            var manifest = ManifestSerializer.DeserializePerSiteManifest(
                File.ReadAllText(manifestPath));
            return manifest is not null &&
                   ManifestBuilder.ValidatePerSiteManifest(manifest).IsValid
                ? manifest
                : null;
        }
        catch
        {
            return null;
        }
    }

    private static string GetExtractionMethod(ContentCandidateSelectionResult candidates)
    {
        return candidates.Source switch
        {
            ContentCandidateSelectionSource.ConfiguredSelector =>
                candidates.SelectedCandidates
                    .Select(candidate => candidate.MatchedSelector)
                    .FirstOrDefault(selector => !string.IsNullOrWhiteSpace(selector))
                ?? "configured-selector",
            ContentCandidateSelectionSource.DiscoveredTemplate =>
                "discovered-template",
            ContentCandidateSelectionSource.GenericFallback =>
                "generic-fallback",
            _ => "none"
        };
    }

    private static IElement? GetSelectedContent(
        HtmlDocumentLoadResult page,
        ContentCandidateSelectionResult candidates)
    {
        var selected = candidates.SelectedCandidates.FirstOrDefault();
        if (selected is not null)
            return selected.Element;
        return page.Document?.Body as IElement ?? page.Document?.DocumentElement;
    }

    private static int GetMeaningfulCharacterCount(
        HtmlDocumentLoadResult page,
        ContentCandidateSelectionResult candidates)
    {
        var text = HtmlTextUtilities.GetVisibleText(
            GetSelectedContent(page, candidates));
        return HtmlTextUtilities.NormalizeWhitespace(text).Length;
    }

    private static int GetMeaningfulWordCount(
        HtmlDocumentLoadResult page,
        ContentCandidateSelectionResult candidates)
    {
        var text = HtmlTextUtilities.NormalizeWhitespace(
            HtmlTextUtilities.GetVisibleText(GetSelectedContent(page, candidates)));
        return string.IsNullOrWhiteSpace(text)
            ? 0
            : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
    }

    private static double GetLinkDensity(
        HtmlDocumentLoadResult page,
        ContentCandidateSelectionResult candidates)
    {
        var selected = GetSelectedContent(page, candidates);
        if (selected is null)
            return 0;
        var textLength = HtmlTextUtilities.GetVisibleText(selected).Length;
        var linkTextLength = selected.QuerySelectorAll("a")
            .Sum(link => HtmlTextUtilities.NormalizeWhitespace(link.TextContent).Length);
        return textLength == 0
            ? 0
            : Math.Min(1, linkTextLength / (double)textLength);
    }

    private static string ConvertToMarkdown(
        HtmlDocumentLoadResult page,
        PlannedPage planned)
    {
        IHtmlDocument document;
        var selected = planned.Candidates.SelectedCandidates.FirstOrDefault();
        if (selected is not null)
        {
            document = new HtmlParser().ParseDocument(
                $"<!doctype html><html><body>{selected.Element.OuterHtml}</body></html>");
        }
        else
        {
            document = page.Document as IHtmlDocument
                ?? new HtmlParser().ParseDocument(page.HtmlText ?? string.Empty);
        }

        foreach (var excluded in planned.PageConfiguration.Profile.ExcludeSelectors.Value)
        {
            foreach (var element in document.QuerySelectorAll(excluded).ToArray())
                element.Parent?.RemoveChild(element);
        }

        document = new HtmlCleanupService().Clean(document);
        var markdown = new MarkdownConverter().Convert(document).Trim();
        if (string.IsNullOrWhiteSpace(markdown) &&
            !string.IsNullOrWhiteSpace(planned.Title.Title))
        {
            markdown = $"# {planned.Title.Title}";
        }
        return markdown;
    }

    private static PerSiteManifestPageEntry StatusEntry(
        string sourceSite,
        string sourceHtml,
        string status,
        string title,
        string finalFilename,
        string relativeOutputPath,
        string? sourceFingerprint,
        string? outputFingerprint,
        string? warning)
    {
        var processingStatus = status switch
        {
            _ when status.Contains("converted", StringComparison.OrdinalIgnoreCase) =>
                ProcessingStatus.Success,
            _ when status.Contains("failed", StringComparison.OrdinalIgnoreCase) =>
                ProcessingStatus.Failed,
            _ when status.Contains("review", StringComparison.OrdinalIgnoreCase) ||
                   status.Contains("modified", StringComparison.OrdinalIgnoreCase) =>
                ProcessingStatus.RequiresReview,
            _ when status.Contains("source-missing", StringComparison.OrdinalIgnoreCase) ||
                   status.Contains("skipped", StringComparison.OrdinalIgnoreCase) ||
                   status.Contains("rejected", StringComparison.OrdinalIgnoreCase) ||
                   status.Contains("unchanged", StringComparison.OrdinalIgnoreCase) ||
                   status.Contains("source-changed", StringComparison.OrdinalIgnoreCase) =>
                ProcessingStatus.Skipped,
            _ => ProcessingStatus.Pending
        };

        return new PerSiteManifestPageEntry
        {
            SourceSite = sourceSite,
            SourceHtml = sourceHtml,
            Title = title,
            PreferredFilename = title,
            SanitizedBaseName = finalFilename,
            FinalFilename = finalFilename,
            RelativeOutputPath = relativeOutputPath,
            SourceFingerprint = sourceFingerprint,
            OutputFingerprint = outputFingerprint,
            Status = processingStatus,
            Warnings = string.IsNullOrWhiteSpace(warning)
                ? Array.Empty<string>()
                : new[] { warning }
        };
    }

    private static PageReportEntry ReportEntry(
        PerSiteManifestPageEntry entry)
    {
        return new PageReportEntry
        {
            SourceSite = entry.SourceSite,
            RelativeSourcePath = entry.SourceHtml,
            Status = entry.Status switch
            {
                ProcessingStatus.Success => "converted",
                ProcessingStatus.Failed => "failed",
                ProcessingStatus.RequiresReview => "needs-review",
                ProcessingStatus.Skipped => "skipped",
                _ => "pending"
            },
            DetectedTitle = entry.Title,
            TitleSource = entry.TitleSource,
            TemplateId = entry.TemplateId,
            MatchedRuleProfile = entry.MatchedProfile,
            ContentSelectorOrMethod = entry.ExtractionMethod ??
                                      entry.ContentSelector,
            PreferredFilename = entry.PreferredFilename,
            FinalFilename = FilenameSanitizer.EnsureMarkdownExtension(entry.FinalFilename),
            MeaningfulCharacterCount = entry.MeaningfulCharacterCount,
            MeaningfulWordCount = entry.MeaningfulWordCount,
            LinkDensity = entry.LinkDensity,
            Confidence = entry.ExtractionConfidence,
            ErrorPageStatus = entry.ErrorPageStatus,
            CollisionStatus = entry.CollisionGroupId is null
                ? "none"
                : entry.CollisionResolutionMethod is null
                    ? "collision"
                    : $"collision-resolved:{entry.CollisionResolutionMethod}",
            SourceFingerprintStatus = entry.SourceFingerprint is null
                ? "unavailable"
                : "present",
            OutputModificationStatus = entry.OutputFingerprint is null
                ? "unavailable"
                : "present",
            Warnings = entry.Warnings,
            FailureDetails = entry.Warnings.FirstOrDefault()
        };
    }

    private static IReadOnlyDictionary<string, int> ReportTotals(
        IReadOnlyCollection<PageReportEntry> entries)
    {
        var totals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["pages"] = entries.Count
        };
        foreach (var group in entries.GroupBy(entry => entry.Status, StringComparer.OrdinalIgnoreCase))
            totals[group.Key] = group.Count();
        return totals;
    }

    private static ProcessingStatus PerSiteStatus(
        IReadOnlyCollection<PerSiteManifestPageEntry> entries)
    {
        if (entries.Any(entry => entry.Status == ProcessingStatus.Failed))
            return ProcessingStatus.Failed;
        if (entries.Any(entry => entry.Status == ProcessingStatus.RequiresReview))
            return ProcessingStatus.RequiresReview;
        if (entries.Any(entry => entry.Status == ProcessingStatus.Success))
            return ProcessingStatus.Success;
        if (entries.Any(entry => entry.Status == ProcessingStatus.Skipped))
            return ProcessingStatus.Skipped;
        return ProcessingStatus.Pending;
    }

    private static ProcessingStatus CollectionStatus(
        IReadOnlyCollection<CollectionManifestWebsiteEntry> websites)
    {
        if (websites.Any(site => site.Status == ProcessingStatus.Failed))
            return ProcessingStatus.Failed;
        if (websites.Any(site => site.Status == ProcessingStatus.RequiresReview))
            return ProcessingStatus.RequiresReview;
        if (websites.Any(site => site.Status == ProcessingStatus.Success))
            return ProcessingStatus.Success;
        if (websites.Any(site => site.Status == ProcessingStatus.Skipped))
            return ProcessingStatus.Skipped;
        return ProcessingStatus.Pending;
    }
}
