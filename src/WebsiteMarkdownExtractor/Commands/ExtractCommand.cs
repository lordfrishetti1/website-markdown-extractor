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
            new AtomicOutputWriter(pathSafety).CleanUpOwnedTemporaryFiles();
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
            var duplicateCandidates = new List<DuplicateDocumentCandidate>();
            var processedPageCount = 0;

            foreach (var inventory in fileDiscovery.ProcessableWebsites
                         .OrderBy(item => item.Website.Name, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(item => item.Website.Name, StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var loadedPages = await LoadPagesAsync(inventory, configuration, cancellationToken);
                var templates = new TemplateDiscoveryService().Discover(inventory, loadedPages);
                var existingManifest = ReadPerSiteManifest(pathSafety, inventory.Website);
                if (existingManifest is not null)
                {
                    var migration = new ManifestMigrationService().Assess(
                        existingManifest,
                        outputExists: inventory.HtmlFiles.Count == 0 ? false : true,
                        outputModified: false,
                        sourceChanged: false);
                    existingManifest.MigrationStatus = migration.Status.ToString();
                    existingManifest.MigrationRequiresReview = migration.RequiresReview;
                    existingManifest.MigrationDiagnostics = migration.Diagnostics;
                }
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
                    var boilerplate = new BoilerplateDetectionService().Detect(
                        templates,
                        loadedPages,
                        page,
                        classification,
                        candidates,
                        pageConfig);
                    var metadata = new MetadataExtractionService().Extract(
                        page.Document!,
                        pageConfig);
                    var language = new LanguageDetectionService().Detect(page.Document!);
                    var completeness = new ContentCompletenessService().Evaluate(
                        page.Document!,
                        candidates,
                        boilerplate,
                        configuration.Defaults.MinimumContentCharacters);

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
                        template,
                        boilerplate,
                        metadata,
                        language,
                        completeness);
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
                    processedPageCount++;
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
                        planned.Classification,
                        planned.Language,
                        configuration.Defaults.LanguageFilter);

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
                        skipped.Author = planned.Metadata.Author;
                        skipped.PublicationDate = planned.Metadata.PublicationDate;
                        skipped.ModificationDate = planned.Metadata.ModificationDate;
                        skipped.DetectedLanguage = planned.Language.PrimaryLanguage.ToString();
                        skipped.MetadataConfidence = MetadataConfidenceToDouble(planned.Metadata.Confidence);
                        skipped.LanguageConfidence = planned.Language.Confidence;
                        skipped.ConfidenceModel = ConfidenceModelFactory.Create(
                            planned.Candidates.Confidence,
                            planned.Candidates.Source,
                            disposition.Kind,
                            MetadataConfidenceToDouble(planned.Metadata.Confidence),
                            planned.Language.Confidence,
                            outputValid: null,
                            completeness: ConfidenceModelFactory.CreateCompleteness(planned.Completeness),
                            dispositionReason: disposition.Reason,
                            processingState: "processing-skipped");
                        skipped.ConfidenceModel = ConfidenceModelFactory.Create(
                            planned.Candidates.Confidence,
                            planned.Candidates.Source,
                            disposition.Kind,
                            MetadataConfidenceToDouble(planned.Metadata.Confidence),
                            planned.Language.Confidence,
                            outputValid: null,
                            completeness: ConfidenceModelFactory.CreateCompleteness(planned.Completeness),
                            dispositionReason: disposition.Reason,
                            processingState: "processing-rejected");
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
                        skipped.Author = planned.Metadata.Author;
                        skipped.PublicationDate = planned.Metadata.PublicationDate;
                        skipped.ModificationDate = planned.Metadata.ModificationDate;
                        skipped.DetectedLanguage = planned.Language.PrimaryLanguage.ToString();
                        skipped.MetadataConfidence = MetadataConfidenceToDouble(planned.Metadata.Confidence);
                        skipped.LanguageConfidence = planned.Language.Confidence;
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
                        review.Author = planned.Metadata.Author;
                        review.PublicationDate = planned.Metadata.PublicationDate;
                        review.ModificationDate = planned.Metadata.ModificationDate;
                        review.DetectedLanguage = planned.Language.PrimaryLanguage.ToString();
                        review.MetadataConfidence = MetadataConfidenceToDouble(planned.Metadata.Confidence);
                        review.LanguageConfidence = planned.Language.Confidence;
                        review.ConfidenceModel = ConfidenceModelFactory.Create(
                            planned.Candidates.Confidence,
                            planned.Candidates.Source,
                            disposition.Kind,
                            MetadataConfidenceToDouble(planned.Metadata.Confidence),
                            planned.Language.Confidence,
                            outputValid: null,
                            completeness: ConfidenceModelFactory.CreateCompleteness(planned.Completeness),
                            dispositionReason: disposition.Reason,
                            processingState: "processing-review");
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
                        var converted = ConvertToMarkdown(
                            page,
                            planned,
                            pathSafety.SourceRoot,
                            configuration.Defaults.PreserveImages,
                            configuration.Defaults.MissingImageAction);
                        var markdown = converted.Markdown;
                        var bodyFingerprint = FingerprintHelper.ComputeFullFingerprint(markdown);
                        var provenance = new ProvenanceSource
                        {
                            SourceSite = inventory.Website.Name,
                            SourceHtml = page.SourceRelativePath,
                            Title = planned.Title.Title ?? namingEntry.Title,
                            Author = planned.Metadata.Author,
                            Date = planned.Metadata.PublicationDate,
                            PublicationDate = planned.Metadata.PublicationDate,
                            ModificationDate = planned.Metadata.ModificationDate,
                            Language = planned.Language.PrimaryLanguage == DetectedPrimaryLanguage.Unknown
                                ? null
                                : planned.Language.PrimaryLanguage.ToString(),
                            AuthorConfidence = planned.Metadata.Author is null
                                ? null
                                : MetadataConfidenceToDouble(planned.Metadata.Confidence),
                            DateConfidence = planned.Metadata.PublicationDate is null
                                ? null
                                : MetadataConfidenceToDouble(planned.Metadata.Confidence),
                            ContentSelector = planned.Candidates.SelectedCandidates
                                .Select(candidate => candidate.MatchedSelector)
                                .FirstOrDefault(selector => !string.IsNullOrWhiteSpace(selector)),
                            TemplateId = planned.Template?.TemplateId,
                            ExtractionConfidence = planned.Candidates.Confidence,
                            ConfidenceModelVersion = ConfidenceModelFactory.ModelVersion,
                            SelectionSource = planned.Candidates.Source.ToString(),
                            Disposition = disposition.Kind.ToString()
                        };
                        var content = FrontmatterWriter.GenerateFrontmatter(
                            provenance,
                            bodyFingerprint) + markdown;
                        var quality = new OutputQualityValidator().Validate(
                            content,
                            configuration.Defaults.OutputQualityMode);
                        if (!quality.IsValid)
                        {
                            failedPages++;
                            var qualityErrors = quality.Diagnostics
                                .Where(diagnostic => diagnostic.IsError)
                                .Select(diagnostic =>
                                    $"OUTPUT-QUALITY:{diagnostic.Category}/{diagnostic.Signal}: {diagnostic.Description}")
                                .ToArray();
                            var failed = StatusEntry(
                                inventory.Website.Name,
                                page.SourceRelativePath,
                                "failed-output-validation",
                                provenance.Title,
                                finalName,
                                relativeOutputPath,
                                sourceFingerprint,
                                null,
                                string.Join(" ", qualityErrors));
                            failed.OutputQualityValid = false;
                            failed.OutputQualityRequiresReview = quality.RequiresReview;
                            failed.OutputQualityDiagnostics = quality.Diagnostics
                                .Select(diagnostic =>
                                    $"{(diagnostic.IsError ? "error" : "review")}:{diagnostic.Category}/{diagnostic.Signal}: {diagnostic.Description}")
                                .ToArray();
                            failed.ConfidenceModel = ConfidenceModelFactory.Create(
                                planned.Candidates.Confidence,
                                planned.Candidates.Source,
                                disposition.Kind,
                                MetadataConfidenceToDouble(planned.Metadata.Confidence),
                                planned.Language.Confidence,
                                outputValid: false,
                                completeness: ConfidenceModelFactory.CreateCompleteness(planned.Completeness),
                                dispositionReason: disposition.Reason,
                                processingState: "processing-failed");
                            siteEntries.Add(failed);
                            reportEntries.Add(ReportEntry(failed));
                            continue;
                        }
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
                        success.ConfidenceModel = ConfidenceModelFactory.Create(
                            planned.Candidates.Confidence,
                            planned.Candidates.Source,
                            disposition.Kind,
                            MetadataConfidenceToDouble(planned.Metadata.Confidence),
                            planned.Language.Confidence,
                            outputValid: true,
                            completeness: ConfidenceModelFactory.CreateCompleteness(planned.Completeness),
                            structure: ConfidenceModelFactory.CreateStructure(
                                new StructuralFidelityService().Evaluate(
                                    (IHtmlDocument)page.Document!,
                                    markdown,
                                    converted.TableConversions)),
                            dispositionReason: disposition.Reason,
                            processingState: "processing-complete");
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
                        success.BoilerplateDecisions = planned.Boilerplate?.Decisions
                            .Select(decision =>
                                $"{decision.Disposition}:{decision.Confidence}:{decision.ElementPath}:{string.Join("|", decision.Evidence.Select(item => item.Signal))}")
                            .ToArray() ?? Array.Empty<string>();
                        success.Author = planned.Metadata.Author;
                        success.PublicationDate = planned.Metadata.PublicationDate;
                        success.ModificationDate = planned.Metadata.ModificationDate;
                        success.DetectedLanguage = planned.Language.PrimaryLanguage.ToString();
                        success.MetadataConfidence = MetadataConfidenceToDouble(planned.Metadata.Confidence);
                        success.LanguageConfidence = planned.Language.Confidence;
                        success.AssetReferences = converted.AssetReferences
                            .Select(asset => $"{asset.Status}:{asset.OriginalReference}:{asset.ResolvedReference ?? "(none)"}")
                            .ToArray();
                        success.MissingImages = converted.AssetReferences
                            .Where(asset => asset.Status is AssetReferenceStatus.LocalMissing or
                                             AssetReferenceStatus.Malformed)
                            .Select(asset => asset.OriginalReference)
                            .ToArray();
                        success.SanitizationDecisions = converted.Sanitization.Decisions
                            .Select(decision => $"{decision.Category}:{decision.Signal}:{decision.Description}")
                            .ToArray();
                        success.TableConversions = converted.TableConversions
                            .Select(table =>
                                $"{table.Action}:{table.Kind}:{table.Confidence:F2}:{string.Join("|", table.Evidence)}")
                            .ToArray();
                        success.OutputQualityValid = quality.IsValid;
                        success.OutputQualityRequiresReview = quality.RequiresReview;
                        success.OutputQualityDiagnostics = quality.Diagnostics
                            .Select(diagnostic =>
                                $"{(diagnostic.IsError ? "error" : "review")}:{diagnostic.Category}/{diagnostic.Signal}: {diagnostic.Description}")
                            .ToArray();
                        if (success.SanitizationDecisions.Count > 0)
                        {
                            success.Warnings = success.Warnings
                                .Concat(success.SanitizationDecisions)
                                .Distinct(StringComparer.Ordinal)
                                .ToArray();
                        }
                        duplicateCandidates.Add(new DuplicateDocumentCandidate(
                            inventory.Website.Name,
                            page.SourceRelativePath,
                            markdown,
                            finalName));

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
                    standardOutput.WriteLine(
                        $"Progress: processed {processedPageCount} page(s); " +
                        $"completed writes {successfulWrites}; failed {failedPages}; " +
                        $"skipped {skippedPages}; review {reviewPages}");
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
                    "1.1",
                    siteEntries,
                    configFingerprint,
                    perSiteStatus);
                var migrationService = new ManifestMigrationService();
                if (existingManifest is not null)
                {
                    migrationService.ApplyV11MigrationFields(
                        perSiteManifest,
                        existingManifest.MigrationDiagnostics);
                    perSiteManifest.MigrationStatus =
                        existingManifest.MigrationStatus;
                    perSiteManifest.MigrationRequiresReview =
                        existingManifest.MigrationRequiresReview;
                    perSiteManifest.MigrationDiagnostics =
                        existingManifest.MigrationDiagnostics;
                }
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

                var incrementalStates = siteEntries
                    .Where(entry => !string.IsNullOrWhiteSpace(entry.SourceFingerprint))
                    .Select(entry => new IncrementalPageState(
                        entry.SourceSite,
                        entry.SourceHtml,
                        entry.SourceFingerprint!,
                        entry.OutputFingerprint,
                        entry.Status switch
                        {
                            ProcessingStatus.Success => "success",
                            ProcessingStatus.RequiresReview => "review",
                            ProcessingStatus.Failed => "failed",
                            _ => "skipped"
                        },
                        entry.Status != ProcessingStatus.Failed))
                    .ToArray();
                var incrementalCheckpoint = new IncrementalProcessingService()
                    .CreateCheckpoint(incrementalStates);
                new AtomicOutputWriter(pathSafety).WriteUtf8Text(
                    Path.Combine(pathSafety.OutputRoot,
                        inventory.Website.OutputDirectoryName,
                        ".extractor",
                        "incremental-checkpoint.json"),
                    new IncrementalProcessingService().Serialize(incrementalCheckpoint));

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

            var duplicateResult = new DuplicateDetectionService().Detect(
                duplicateCandidates,
                configuration.Defaults.NearDuplicateThreshold);
            var duplicateWarnings = duplicateResult.Groups
                .Select(group =>
                    $"{group.Kind} duplicate group {group.GroupId}: " +
                    string.Join(", ",
                        group.Members.Select(member =>
                            $"{member.SourceSite}/{member.SourceRelativePath}")))
                .ToArray();
            foreach (var entry in collectionWebsiteEntries)
            {
                entry.Warnings = entry.Warnings
                    .Concat(duplicateWarnings.Where(warning =>
                        warning.Contains(
                            entry.SourceSite + "/",
                            StringComparison.OrdinalIgnoreCase)))
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
            }

            var collectionStatus = CollectionStatus(collectionWebsiteEntries);
            var collectionManifest = ManifestBuilder.CreateCollectionManifest(
                pathSafety.SourceRoot,
                pathSafety.OutputRoot,
                "1",
                "1.1",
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
                    Pages = duplicateResult.Groups
                        .SelectMany(group => group.Members)
                        .Select(member => new PageReportEntry
                        {
                            SourceSite = member.SourceSite,
                            RelativeSourcePath = member.SourceRelativePath,
                            Status = member.Kind == DuplicateKind.Exact
                                ? "exact-duplicate"
                                : "near-duplicate",
                            FinalFilename = member.FinalFilename,
                            Confidence = member.Similarity,
                            ExactDuplicateGroupId = member.Kind == DuplicateKind.Exact
                                ? duplicateResult.Groups
                                    .First(group => group.Members.Contains(member))
                                    .GroupId
                                : null,
                            NearDuplicateGroupIds = member.Kind == DuplicateKind.Near
                                ? duplicateResult.Groups
                                    .Where(group => group.Members.Contains(member))
                                    .Select(group => group.GroupId)
                                    .ToArray()
                                : Array.Empty<string>(),
                            Warnings = new[]
                            {
                                $"Duplicate group; no merge/delete/overwrite performed."
                            }
                        })
                        .ToArray(),
                    Totals = new Dictionary<string, int>
                    {
                        ["websites"] = collectionWebsiteEntries.Count,
                        ["converted"] = successfulWrites,
                        ["failed"] = failedPages,
                        ["skipped"] = skippedPages,
                        ["review"] = reviewPages,
                        ["exact_duplicate_groups"] = duplicateResult.Groups.Count(group =>
                            group.Kind == DuplicateKind.Exact),
                        ["near_duplicate_groups"] = duplicateResult.Groups.Count(group =>
                            group.Kind == DuplicateKind.Near)
                    },
                    Warnings = duplicateWarnings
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

    private static double MetadataConfidenceToDouble(MetadataConfidenceCategory confidence) =>
        confidence switch
        {
            MetadataConfidenceCategory.High => 0.90,
            MetadataConfidenceCategory.Medium => 0.65,
            _ => 0.35
        };

    private sealed record PlannedPage(
        PageConfigurationResolution PageConfiguration,
        ContentCandidateSelectionResult Candidates,
        ErrorPageClassificationResult Classification,
        PageTitleDetectionResult Title,
        DiscoveredTemplate? Template,
        BoilerplateDetectionResult? Boilerplate,
        AuthorDateMetadataResult Metadata,
        LanguageClassificationResult Language,
        ContentCompletenessResult Completeness);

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

    private static (
        string Markdown,
        HtmlSanitizationResult Sanitization,
        IReadOnlyList<TableRetentionInfo> TableConversions,
        IReadOnlyList<AssetReferenceEvidence> AssetReferences) ConvertToMarkdown(
        HtmlDocumentLoadResult page,
        PlannedPage planned,
        string sourceRoot,
        bool preserveImages,
        string missingImageAction)
    {
        if (page.Document is IHtmlDocument sourceDocument &&
            planned.Boilerplate is not null)
        {
            foreach (var element in planned.Boilerplate.ExcludedElements
                         .Where(element => element.Parent is not null)
                         .ToArray())
            {
                element.Parent?.RemoveChild(element);
            }
        }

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
        if (planned.Boilerplate is not null)
        {
            foreach (var element in planned.Boilerplate.ExcludedElements
                         .Where(element => element.Parent is not null)
                         .ToArray())
            {
                element.Parent?.RemoveChild(element);
            }
        }

        var sanitizer = new HtmlCleanupService();
        var sanitization = sanitizer.Sanitize(document);
        document = sanitization.Document;
        var converter = new MarkdownConverter();
        var assetContext = string.IsNullOrWhiteSpace(page.AbsoluteSourcePath)
            ? null
            : new AssetResolutionContext
            {
                SourceRoot = sourceRoot,
                SourceHtmlPath = page.AbsoluteSourcePath
            };
        var markdown = converter.Convert(
            document,
            assetContext,
            missingImageAction,
            preserveImages).Trim();
        if (string.IsNullOrWhiteSpace(markdown) &&
            !string.IsNullOrWhiteSpace(planned.Title.Title))
        {
            markdown = $"# {planned.Title.Title}";
        }
        return (
            markdown,
            sanitization.Sanitization,
            converter.TableConversions,
            converter.AssetReferences);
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
            SanitizationDecisions = entry.SanitizationDecisions,
            TableConversions = entry.TableConversions,
            BoilerplateDecisions = entry.BoilerplateDecisions,
            Author = entry.Author,
            PublicationDate = entry.PublicationDate,
            ModificationDate = entry.ModificationDate,
            DetectedLanguage = entry.DetectedLanguage,
            MetadataConfidence = entry.MetadataConfidence,
            LanguageConfidence = entry.LanguageConfidence,
            MissingImages = entry.MissingImages,
            AssetReferences = entry.AssetReferences,
            OutputQualityValid = entry.OutputQualityValid,
            OutputQualityRequiresReview = entry.OutputQualityRequiresReview,
            OutputQualityDiagnostics = entry.OutputQualityDiagnostics,
            Warnings = entry.Warnings,
            FailureDetails = entry.Warnings.FirstOrDefault(),
            ConfidenceModel = entry.ConfidenceModel ?? ConfidenceModelFactory.Create(
                entry.ExtractionConfidence,
                entry.ExtractionMethod is null
                    ? ContentCandidateSelectionSource.None
                    : entry.ExtractionMethod.Contains("generic", StringComparison.OrdinalIgnoreCase)
                        ? ContentCandidateSelectionSource.GenericFallback
                        : ContentCandidateSelectionSource.ConfiguredSelector,
                entry.Status switch
                {
                    ProcessingStatus.RequiresReview => PageDispositionDecisionKind.NeedsReview,
                    ProcessingStatus.Skipped => PageDispositionDecisionKind.Skipped,
                    ProcessingStatus.Failed => PageDispositionDecisionKind.Rejected,
                    _ => PageDispositionDecisionKind.Ready
                },
                entry.MetadataConfidence,
                entry.LanguageConfidence,
                entry.OutputQualityValid ? true : null),
            DispositionReason = entry.ConfidenceModel?.DispositionReason,
            ProcessingState = entry.ConfidenceModel?.ProcessingState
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
