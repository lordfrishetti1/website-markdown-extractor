using System.Text.Json;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Manifests;
using WebsiteMarkdownExtractor.Naming;
using WebsiteMarkdownExtractor.Reporting;
using WebsiteMarkdownExtractor.Reruns;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Commands;

public sealed class DryRunCommand
{
    private readonly YamlConfigurationLoader _loader = new();
    private readonly ConfigurationValidator _validator = new();
    private readonly WebsiteDiscoveryService _websiteDiscovery = new();
    private readonly HtmlFileDiscoveryService _htmlDiscovery = new();
    private readonly HtmlDocumentLoader _htmlLoader = new();
    private readonly TemplateDiscoveryService _templateDiscovery = new();
    private readonly PageConfigurationResolver _configurationResolver = new();
    private readonly ContentCandidateScoringService _candidateScoring = new();
    private readonly ErrorPageClassifier _errorClassifier = new();
    private readonly PageTitleDetectionService _titleDetector = new();
    private readonly FilenameSanitizer _filenameSanitizer = new();

    public async Task<int> RunAsync(
        string[] args,
        TextWriter standardOutput,
        TextWriter standardError,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(standardOutput);
        ArgumentNullException.ThrowIfNull(standardError);

        if (args.Length != 6 ||
            !string.Equals(args[0], "--source", StringComparison.Ordinal) ||
            !string.Equals(args[2], "--output", StringComparison.Ordinal) ||
            !string.Equals(args[4], "--config", StringComparison.Ordinal))
        {
            standardError.WriteLine(
                "Usage: WebsiteMarkdownExtractor dry-run --source <path> --output <path> --config <path>");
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

            var sourceRoot = Path.GetFullPath(sourceArgument);
            var configuration = _loader.Load(configArgument);
            var validation = _validator.Validate(configuration, configArgument);
            if (!validation.IsValid)
            {
                foreach (var diagnostic in validation.Errors)
                    standardError.WriteLine(diagnostic);
                return 1;
            }

            var pathSafety = new PathSafetyValidator(sourceRoot, outputArgument);
            var collection = _websiteDiscovery.Discover(pathSafety.SourceRoot, configuration);
            if (!collection.IsValid)
            {
                DiscoveryReportService.Publish(collection, null, pathSafety, standardOutput, standardError);
                foreach (var message in DiscoveryReportService.Distinct(
                             collection.Diagnostics.Where(item => item.IsError).Select(item => item.Message)))
                    standardError.WriteLine(message);
                return 1;
            }

            var htmlDiscovery = _htmlDiscovery.Discover(collection, pathSafety);
            DiscoveryReportService.Publish(collection, htmlDiscovery, pathSafety, standardOutput, standardError);
            if (htmlDiscovery.HasFatalErrors)
            {
                foreach (var message in DiscoveryReportService.Distinct(
                             htmlDiscovery.Diagnostics.Where(item => item.IsError).Select(item => item.Message)))
                    standardError.WriteLine(message);
                return 1;
            }

            foreach (var message in DiscoveryReportService.Distinct(
                         htmlDiscovery.FailedWebsites.SelectMany(item => item.Diagnostics)
                             .Where(item => item.IsError).Select(item => item.Message)))
                standardError.WriteLine(message);
            DiscoveryReportService.WritePartitionSummary(htmlDiscovery, standardOutput);
            if (htmlDiscovery.ProcessableWebsites.Count == 0)
            {
                standardError.WriteLine(
                    "Zero-output: no website could be analyzed. " +
                    $"{htmlDiscovery.WithheldWebsites.Count} website(s) are withheld pending boundary review and " +
                    $"{htmlDiscovery.FailedWebsites.Count} failed during discovery. " +
                    $"See {DiscoveryReport.FileName} in the output directory.");
                return 1;
            }

            var allPageStates = new List<DryRunPageState>();
            var allReportPages = new List<PageReportEntry>();
            var reportLocations = new List<string>();
            var totalConvertedOrProposed = 0;

            foreach (var inventory in htmlDiscovery.ProcessableWebsites
                         .OrderBy(item => item.Website.Name, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(item => item.Website.Name, StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var loadedPages = new List<HtmlDocumentLoadResult>();
                foreach (var file in inventory.HtmlFiles
                             .OrderBy(file => file.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(file => file.SourceRelativePath, StringComparer.Ordinal))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    loadedPages.Add(await _htmlLoader.LoadAsync(
                        file,
                        inventory.Website,
                        configuration,
                        cancellationToken));
                }

                var templates = _templateDiscovery.Discover(inventory, loadedPages);
                var namingEntries = new List<PageNamingEntry>();
                var loadedUsable = loadedPages
                    .Where(page => page.Document is not null &&
                                   page.IsSuccessful &&
                                   !page.RequiresReview)
                    .OrderBy(page => page.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(page => page.SourceRelativePath, StringComparer.Ordinal)
                    .ToArray();

                foreach (var page in loadedUsable)
                {
                    var discoveredTemplate = templates.Templates.FirstOrDefault(template =>
                        template.PagePaths.Contains(
                            page.SourceRelativePath,
                            OperatingSystem.IsWindows()
                                ? StringComparer.OrdinalIgnoreCase
                                : StringComparer.Ordinal));

                    var pageConfiguration = _configurationResolver.Resolve(
                        configuration,
                        new PageMatchContext
                        {
                            WebsiteName = inventory.Website.Name,
                            SourceDirectory = inventory.Website.SourceDirectory,
                            RelativeSourcePath = page.SourceRelativePath,
                            TemplateId = discoveredTemplate?.TemplateId,
                            Document = page.Document
                        });
                    var candidates = _candidateScoring.Select(
                        page.Document!,
                        pageConfiguration,
                        discoveredTemplate);
                    var classification = _errorClassifier.Classify(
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
                        discoveredTemplate);
                    var title = _titleDetector.Detect(
                        templates,
                        loadedPages,
                        page,
                        classification,
                        candidates,
                        pageConfiguration);

                    var titleText = title.Title ?? "document";
                    var sanitized = _filenameSanitizer.SanitizeFilename(titleText);
                    var baseName = Path.GetFileNameWithoutExtension(sanitized);
                    namingEntries.Add(new PageNamingEntry
                    {
                        SourceSite = inventory.Website.Name,
                        SourceHtml = page.SourceRelativePath,
                        Title = titleText,
                        SanitizedBaseName = baseName,
                        MeaningfulPathComponents = BuildMeaningfulComponents(page.SourceRelativePath)
                    });
                }

                var establishedNames = ReadEstablishedNames(pathSafety, inventory.Website);
                var detector = new CollisionDetector();
                var resolver = new CollisionResolver(detector, _filenameSanitizer);
                var namingPlanner = new NamingPlanner(detector, resolver);
                var namingPlan = namingPlanner.CreateNamingPlan(
                    inventory.Website.Name,
                    namingEntries,
                    establishedNames);

                var manifest = ReadPerSiteManifest(pathSafety, inventory.Website);
                var manifestPages = manifest?.Pages
                    .ToDictionary(page => page.SourceHtml, StringComparer.OrdinalIgnoreCase)
                    ?? new Dictionary<string, PerSiteManifestPageEntry>(StringComparer.OrdinalIgnoreCase);

                var sitePageStates = new List<DryRunPageState>();
                var siteReportPages = new List<PageReportEntry>();
                var pageAnalysis = BuildDryRunPageAnalysis(
                    loadedPages,
                    templates,
                    configuration,
                    inventory.Website);

                foreach (var loadedPage in loadedPages
                             .OrderBy(page => page.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(page => page.SourceRelativePath, StringComparer.Ordinal))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var namingEntry = namingPlan.GetEntry(loadedPage.SourceRelativePath);
                    var finalName = namingEntry?.FinalBaseName;
                    finalName = string.IsNullOrWhiteSpace(finalName)
                        ? null
                        : FilenameSanitizer.RemoveMarkdownExtension(finalName);
                    var relativeOutputPath = finalName is null
                        ? null
                        : $"{inventory.Website.OutputDirectoryName}/{FilenameSanitizer.EnsureMarkdownExtension(finalName)}";
                    var destination = relativeOutputPath is null
                        ? null
                        : Path.Combine(pathSafety.OutputRoot,
                            relativeOutputPath.Replace('/', Path.DirectorySeparatorChar));

                    var sourceFingerprint = loadedPage.Document is null
                        ? null
                        : ComputeSourceFingerprint(FindAbsolutePath(inventory, loadedPage.SourceRelativePath));
                    manifestPages.TryGetValue(loadedPage.SourceRelativePath, out var manifestEntry);

                    OutputOwnershipStatus? ownership = null;
                    if (destination is not null && File.Exists(destination))
                    {
                        var ownershipVerifier = new OutputOwnershipVerifier(pathSafety);
                        var ownershipResult = ownershipVerifier.Verify(
                            destination,
                            manifestEntry,
                            inventory.Website.Name,
                            loadedPage.SourceRelativePath,
                            relativeOutputPath);
                        ownership = ownershipResult.Status;
                    }

                    var rerunDecision = new RerunPlanner().Plan(new RerunInputs(
                        SourceExists: File.Exists(FindAbsolutePath(inventory, loadedPage.SourceRelativePath)),
                        CurrentSourceFingerprint: sourceFingerprint,
                        ManifestSourceFingerprint: manifestEntry?.SourceFingerprint,
                        ManifestOutputFingerprint: manifestEntry?.OutputFingerprint,
                        PreserveEstablishedNames: configuration.Defaults.PreserveEstablishedNames,
                        DeleteMissingOutputs: configuration.Defaults.DeleteMissingOutputs,
                        RerunPolicy: configuration.Defaults.RerunPolicy,
                        ModifiedOutputAction: configuration.Defaults.ModifiedOutputAction,
                        MissingSourceAction: configuration.Defaults.MissingSourceAction,
                        OwnershipStatus: ownership,
                        OutputExists: destination is null ? null : File.Exists(destination)));

                    if (namingEntry is null)
                    {
                        rerunDecision = new RerunDecision(
                            RerunState.OutputMissing,
                            RerunAction.RequiresReview,
                            false,
                            true,
                            "NEEDS-REVIEW",
                            "A safe proposed filename could not be planned.");
                    }

                    var warnings = loadedPage.Diagnostics
                        .Where(diagnostic => diagnostic.RequiresReview || diagnostic.IsError)
                        .Select(diagnostic => diagnostic.Message)
                        .ToList();
                    pageAnalysis.TryGetValue(
                        loadedPage.SourceRelativePath,
                        out var analysis);
                    if (analysis is not null)
                    {
                        warnings.AddRange(analysis.Warnings);
                        warnings = warnings.Distinct(StringComparer.Ordinal).ToList();
                    }

                    var reportStatus = rerunDecision.ReportCode;
                    if (analysis is not null)
                    {
                        if (analysis.Disposition.Kind == PageDispositionDecisionKind.Rejected)
                        {
                            reportStatus = analysis.Disposition.ReportStatus;
                        }
                        else if (analysis.Disposition.Kind == PageDispositionDecisionKind.NeedsReview)
                        {
                            reportStatus = "NEEDS-REVIEW";
                        }
                        else if (analysis.Disposition.Kind == PageDispositionDecisionKind.Skipped)
                        {
                            reportStatus = analysis.Disposition.ReportStatus;
                        }
                        else if (rerunDecision.Action == RerunAction.RequiresReview &&
                                 rerunDecision.State is RerunState.SourceMissing)
                        {
                            reportStatus = rerunDecision.ReportCode;
                        }
                        else
                        {
                            reportStatus = rerunDecision.ReportCode;
                        }
                    }

                    var reportFinalFilename = finalName is null
                        ? "NEEDS-REVIEW"
                        : FilenameSanitizer.EnsureMarkdownExtension(finalName);

                    var pageState = new DryRunPageState
                    {
                        SourceSite = inventory.Website.Name,
                        RelativeSourcePath = loadedPage.SourceRelativePath,
                        ProposedAction = reportStatus,
                        FinalFilename = reportFinalFilename,
                        RelativeOutputPath = relativeOutputPath ?? "",
                        SourceFingerprintStatus = sourceFingerprint is null
                            ? "unavailable"
                            : (manifestEntry is null
                                ? "new"
                                : string.Equals(sourceFingerprint, manifestEntry.SourceFingerprint,
                                    StringComparison.OrdinalIgnoreCase)
                                    ? "unchanged"
                                    : "changed"),
                        OutputModificationStatus = ownership?.ToString() ?? "new",
                        CollisionStatus = namingEntry?.CollisionGroupId is null
                            ? "none"
                            : (namingEntry.ResolutionMethod is null
                                ? "collision"
                                : $"collision-resolved:{namingEntry.ResolutionMethod}"),
                        MeaningfulCharacterCount = analysis?.MeaningfulCharacterCount ?? 0,
                        MeaningfulWordCount = analysis?.MeaningfulWordCount ?? 0,
                        LinkDensity = analysis?.LinkDensity,
                        Confidence = analysis?.Confidence,
                        TemplateId = analysis?.TemplateId,
                        TitleSource = analysis?.TitleSource,
                        MatchedRuleProfile = analysis?.MatchedRuleProfile,
                        ContentSelectorOrMethod = analysis?.ContentSelectorOrMethod,
                        ErrorPageStatus = analysis?.ErrorPageStatus,
                        Author = analysis?.Metadata.Author,
                        PublicationDate = analysis?.Metadata.PublicationDate,
                        ModificationDate = analysis?.Metadata.ModificationDate,
                        OriginalDateText = analysis?.Metadata.OriginalDateText,
                        Category = analysis?.Metadata.Category,
                        TitleEvidence = analysis?.TitleEvidence ?? Array.Empty<string>(),
                        MetadataEvidence = analysis?.Metadata.Evidence
                            .Select(item => $"{item.Category}/{item.Signal}/{item.Confidence}: {item.Description}")
                            .ToArray() ?? Array.Empty<string>(),
                        DetectedLanguage = analysis?.Language.PrimaryLanguage.ToString(),
                        SanitizationDecisions = Array.Empty<string>(),
                        TableConversions = Array.Empty<string>(),
                        BoilerplateDecisions = analysis?.Boilerplate.Decisions
                            .Select(decision =>
                                $"{decision.Disposition}:{decision.Confidence}:{decision.ElementPath}")
                            .ToArray() ?? Array.Empty<string>(),
                        OutputQualityValid = true,
                        OutputQualityRequiresReview = analysis?.Metadata.RequiresReview == true,
                        OutputQualityDiagnostics = analysis?.Metadata.Evidence
                            .Where(item => item.Confidence == MetadataConfidenceCategory.Low)
                            .Select(item => $"review:metadata/{item.Signal}: {item.Description}")
                            .ToArray() ?? Array.Empty<string>(),
                        Warnings = warnings,
                        ConfidenceModel = ConfidenceModelFactory.Create(
                            analysis?.Confidence,
                            GetSelectionSource(analysis?.ContentSelectorOrMethod),
                            analysis?.Disposition.Kind ?? PageDispositionDecisionKind.NeedsReview,
                            metadataConfidence: GetMetadataConfidence(analysis?.Metadata),
                            languageConfidence: analysis?.Language.Confidence,
                            outputValid: null,
                            completeness: ConfidenceModelFactory.CreateCompleteness(analysis?.Completeness),
                            dispositionReason: analysis?.Disposition.Reason ?? "",
                            processingState: "processing-ready"),
                        DispositionReason = analysis?.Disposition.Reason,
                        ProcessingState = "processing-ready"
                    };
                    sitePageStates.Add(pageState);
                    allPageStates.Add(pageState);

                    siteReportPages.Add(new PageReportEntry
                    {
                        SourceSite = inventory.Website.Name,
                        RelativeSourcePath = loadedPage.SourceRelativePath,
                        Status = reportStatus,
                        DetectedTitle = namingEntry?.Title,
                        TitleSource = analysis?.TitleSource,
                        TemplateId = analysis?.TemplateId,
                        MatchedRuleProfile = analysis?.MatchedRuleProfile,
                        ContentSelectorOrMethod = analysis?.ContentSelectorOrMethod,
                        FinalFilename = pageState.FinalFilename,
                        PreferredFilename = namingEntry?.SanitizedBaseName,
                        CollisionStatus = pageState.CollisionStatus,
                        SourceFingerprintStatus = pageState.SourceFingerprintStatus,
                        OutputModificationStatus = pageState.OutputModificationStatus,
                        MeaningfulCharacterCount = analysis?.MeaningfulCharacterCount ?? 0,
                        MeaningfulWordCount = analysis?.MeaningfulWordCount ?? 0,
                        LinkDensity = analysis?.LinkDensity,
                        Confidence = analysis?.Confidence,
                        ErrorPageStatus = analysis?.ErrorPageStatus,
                        Author = analysis?.Metadata.Author,
                        PublicationDate = analysis?.Metadata.PublicationDate,
                        ModificationDate = analysis?.Metadata.ModificationDate,
                        OriginalDateText = analysis?.Metadata.OriginalDateText,
                        Category = analysis?.Metadata.Category,
                        TitleEvidence = analysis?.TitleEvidence ?? Array.Empty<string>(),
                        MetadataEvidence = analysis?.Metadata.Evidence
                            .Select(item => $"{item.Category}/{item.Signal}/{item.Confidence}: {item.Description}")
                            .ToArray() ?? Array.Empty<string>(),
                        DetectedLanguage = analysis?.Language.PrimaryLanguage.ToString(),
                        SanitizationDecisions = Array.Empty<string>(),
                        TableConversions = Array.Empty<string>(),
                        BoilerplateDecisions = analysis?.Boilerplate.Decisions
                            .Select(decision =>
                                $"{decision.Disposition}:{decision.Confidence}:{decision.ElementPath}")
                            .ToArray() ?? Array.Empty<string>(),
                        OutputQualityValid = true,
                        OutputQualityRequiresReview = analysis?.Metadata.RequiresReview == true,
                        OutputQualityDiagnostics = analysis?.Metadata.Evidence
                            .Where(item => item.Confidence == MetadataConfidenceCategory.Low)
                            .Select(item => $"review:metadata/{item.Signal}: {item.Description}")
                            .ToArray() ?? Array.Empty<string>(),
                        Warnings = warnings,
                        FailureDetails = rerunDecision.Action == RerunAction.RequiresReview
                            ? rerunDecision.Reason
                            : null,
                        ConfidenceModel = pageState.ConfidenceModel,
                        DispositionReason = pageState.DispositionReason,
                        ProcessingState = pageState.ProcessingState
                    });

                    if (rerunDecision.ShouldWrite &&
                        analysis?.Disposition.RequiresReview != true &&
                        analysis?.Disposition.IsRejected != true)
                        totalConvertedOrProposed++;
                }

                var missingManifestPages = manifest?.Pages
                    .Where(page => !loadedPages.Any(loaded =>
                        string.Equals(loaded.SourceRelativePath, page.SourceHtml,
                            StringComparison.OrdinalIgnoreCase)))
                    .ToArray() ?? Array.Empty<PerSiteManifestPageEntry>();

                foreach (var missing in missingManifestPages)
                {
                    var missingPageState = new DryRunPageState
                    {
                        SourceSite = inventory.Website.Name,
                        RelativeSourcePath = missing.SourceHtml,
                        ProposedAction = "SOURCE-MISSING",
                        FinalFilename = FilenameSanitizer.EnsureMarkdownExtension(missing.FinalFilename),
                        RelativeOutputPath = missing.RelativeOutputPath,
                        SourceFingerprintStatus = "missing",
                        OutputModificationStatus = "preserved",
                        CollisionStatus = "none",
                        Warnings = new[] { "Source file is missing; existing Markdown is preserved." }
                    };
                    sitePageStates.Add(missingPageState);
                    allPageStates.Add(missingPageState);
                    siteReportPages.Add(new PageReportEntry
                    {
                        SourceSite = inventory.Website.Name,
                        RelativeSourcePath = missing.SourceHtml,
                        Status = "SOURCE-MISSING",
                        FinalFilename = missingPageState.FinalFilename,
                        SourceFingerprintStatus = "missing",
                        OutputModificationStatus = "preserved",
                        Warnings = missingPageState.Warnings
                    });
                }

                var siteTotals = BuildTotals(sitePageStates);
                var conversionReport = new ConversionReport
                {
                    ReportVersion = "1",
                    ProcessingMode = "dry-run",
                    SourceSite = inventory.Website.Name,
                    OutputDirectory = inventory.Website.OutputDirectoryName,
                    Pages = siteReportPages,
                    Totals = siteTotals
                };
                var reportResult = new ReportWriter(pathSafety).WriteConversionReport(
                    Path.Combine(pathSafety.OutputRoot, inventory.Website.OutputDirectoryName),
                    conversionReport);
                reportLocations.AddRange(reportResult.WrittenPaths);
            }

            var totals = BuildTotals(allPageStates);
            totals["proposed"] = totalConvertedOrProposed;
            var collectionReport = new CollectionReport
            {
                ReportVersion = "1",
                ProcessingMode = "dry-run",
                Websites = collection.Websites.Select(site => site.Name).ToArray(),
                Pages = allPageStates.Select(state => new PageReportEntry
                {
                    SourceSite = state.SourceSite,
                    RelativeSourcePath = state.RelativeSourcePath,
                    Status = state.ProposedAction,
                    FinalFilename = state.FinalFilename,
                    CollisionStatus = state.CollisionStatus,
                    SourceFingerprintStatus = state.SourceFingerprintStatus,
                    OutputModificationStatus = state.OutputModificationStatus,
                    MeaningfulCharacterCount = state.MeaningfulCharacterCount,
                    MeaningfulWordCount = state.MeaningfulWordCount,
                    LinkDensity = state.LinkDensity,
                    Confidence = state.Confidence,
                    TemplateId = state.TemplateId,
                    TitleSource = state.TitleSource,
                    MatchedRuleProfile = state.MatchedRuleProfile,
                    ContentSelectorOrMethod = state.ContentSelectorOrMethod,
                    ErrorPageStatus = state.ErrorPageStatus,
                    Warnings = state.Warnings,
                    ConfidenceModel = state.ConfidenceModel,
                    DispositionReason = state.DispositionReason,
                    ProcessingState = state.ProcessingState
                }).ToArray(),
                Totals = totals
            };
            var collectionReportResult = new ReportWriter(pathSafety)
                .WriteCollectionReport(pathSafety.OutputRoot, collectionReport);
            reportLocations.AddRange(collectionReportResult.WrittenPaths);

            var state = new DryRunState
            {
                StateVersion = "1",
                ProcessingMode = "dry-run",
                SourceRoot = pathSafety.SourceRoot,
                OutputRoot = pathSafety.OutputRoot,
                Pages = allPageStates,
                Totals = totals
            };
            var stateJson = JsonSerializer.Serialize(state, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
            });
            var statePath = Path.Combine(pathSafety.OutputRoot, ".extractor", "dry-run-state.json");
            var stateWrite = new AtomicOutputWriter(pathSafety)
                .WriteUtf8Text(statePath, stateJson);
            reportLocations.Add(stateWrite.DestinationPath);

            standardOutput.WriteLine("Dry-run mode");
            standardOutput.WriteLine($"Source root: {pathSafety.SourceRoot}");
            standardOutput.WriteLine($"Output root: {pathSafety.OutputRoot}");
            foreach (var action in totals.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                standardOutput.WriteLine($"  {action.Key}: {action.Value}");
            standardOutput.WriteLine("Reports:");
            foreach (var location in reportLocations.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                standardOutput.WriteLine($"  {location}");

            if (Directory.EnumerateFiles(pathSafety.OutputRoot, "*.md", SearchOption.AllDirectories)
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                    StringComparison.OrdinalIgnoreCase))
                .Any())
            {
                // Existing Markdown is preserved and is not evidence of this dry-run creating it.
            }

            DiscoveryReportService.Publish(
                collection,
                htmlDiscovery,
                pathSafety,
                TextWriter.Null,
                standardError,
                new ProcessingOutcome("dry-run", 0, 0, totalConvertedOrProposed));
            return 0;
        }
        catch (OperationCanceledException)
        {
            standardError.WriteLine("Dry-run mode was cancelled.");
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
            exception is IOException or UnauthorizedAccessException or PathSafetyException)
        {
            standardError.WriteLine($"Dry-run mode could not safely plan extraction: {exception.Message}");
            return 1;
        }
    }

    private static IReadOnlyDictionary<string, DryRunPageAnalysis> BuildDryRunPageAnalysis(
        IReadOnlyList<HtmlDocumentLoadResult> loadedPages,
        WebsiteTemplateDiscoveryResult templates,
        ExtractorConfiguration configuration,
        DiscoveredWebsite website)
    {
        var result = new Dictionary<string, DryRunPageAnalysis>(StringComparer.OrdinalIgnoreCase);
        var resolver = new PageConfigurationResolver();
        var candidateScoring = new ContentCandidateScoringService();
        var errorClassifier = new ErrorPageClassifier();
        var titleDetector = new PageTitleDetectionService();

        foreach (var page in loadedPages
                     .Where(page => page.Document is not null)
                     .OrderBy(page => page.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(page => page.SourceRelativePath, StringComparer.Ordinal))
        {
            var template = templates.Templates.FirstOrDefault(item =>
                item.PagePaths.Contains(
                    page.SourceRelativePath,
                    OperatingSystem.IsWindows()
                        ? StringComparer.OrdinalIgnoreCase
                        : StringComparer.Ordinal));
            var pageConfiguration = resolver.Resolve(
                configuration,
                new PageMatchContext
                {
                    WebsiteName = website.Name,
                    SourceDirectory = website.SourceDirectory,
                    RelativeSourcePath = page.SourceRelativePath,
                    TemplateId = template?.TemplateId,
                    Document = page.Document
                });
            var candidates = candidateScoring.Select(
                page.Document!,
                pageConfiguration,
                template);
            var classification = errorClassifier.Classify(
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
            var title = titleDetector.Detect(
                templates,
                loadedPages,
                page,
                classification,
                candidates,
                pageConfiguration);
            var metadata = new MetadataExtractionService().Extract(
                page.Document!,
                pageConfiguration);
            var language = new LanguageDetectionService().Detect(page.Document!);
            var boilerplate = new BoilerplateDetectionService().Detect(
                templates,
                loadedPages,
                page,
                classification,
                candidates,
                pageConfiguration);

            var selectedText = candidates.SelectedCandidates.Count > 0
                ? string.Join(
                    "\n",
                    candidates.SelectedCandidates
                        .Select(candidate => HtmlTextUtilities.GetVisibleText(candidate.Element)))
                : HtmlTextUtilities.GetVisibleText(
                    page.Document!.Body ?? page.Document.DocumentElement);
            var normalizedText = HtmlTextUtilities.NormalizeWhitespace(selectedText);
            var characterCount = normalizedText.Length;
            var wordCount = string.IsNullOrWhiteSpace(normalizedText)
                ? 0
                : normalizedText.Split(
                        (char[]?)null,
                        StringSplitOptions.RemoveEmptyEntries)
                    .Length;

            var visibleTextLength = normalizedText.Length;
            var linkTextLength = candidates.SelectedCandidates.Count > 0
                ? candidates.SelectedCandidates.Sum(candidate =>
                    candidate.Element.QuerySelectorAll("a")
                        .Sum(link => HtmlTextUtilities.NormalizeWhitespace(link.TextContent).Length))
                : page.Document!.QuerySelectorAll("a")
                    .Sum(link => HtmlTextUtilities.NormalizeWhitespace(link.TextContent).Length);
            var linkDensity = visibleTextLength == 0
                ? 0
                : Math.Min(1, linkTextLength / (double)visibleTextLength);

            var contentMethod = candidates.Source switch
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

            var warnings = candidates.Diagnostics
                .Concat(classification.Diagnostics)
                .Concat(title.Diagnostics)
                .Concat(page.Diagnostics.Select(diagnostic => diagnostic.Message))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Where(value => !value.StartsWith(
                    "No configured website matched",
                    StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            var confidence = candidates.NeedsReview
                ? 0.0
                : candidates.Confidence;
            if (!candidates.NeedsReview && confidence == 0)
            {
                confidence = classification.Confidence switch
                {
                    PageConfidenceCategory.High => 0.85,
                    PageConfidenceCategory.Medium => 0.55,
                    PageConfidenceCategory.Low => 0.25,
                    PageConfidenceCategory.Rejected => 0.0,
                    _ => 0.0
                };
            }

            var errorPageStatus = candidates.SelectedCandidates.Count > 0 &&
                                  classification.Kind == PageClassificationKind.Content
                ? "Content/Continue"
                : $"{classification.Kind}/{classification.Disposition}";

            var disposition = new PageDispositionDecisionService().Decide(
                candidates,
                classification,
                language,
                configuration.Defaults.LanguageFilter);
            var completeness = new ContentCompletenessService().Evaluate(
                page.Document!,
                candidates,
                boilerplate,
                configuration.Defaults.MinimumContentCharacters);

            result[page.SourceRelativePath] = new DryRunPageAnalysis(
                characterCount,
                wordCount,
                linkDensity,
                confidence,
                template?.TemplateId,
                title.Source.ToString(),
                title.Evidence
                    .Select(item => $"{item.Source}: {item.Description}")
                    .ToArray(),
                pageConfiguration.MatchingRules.FirstOrDefault()
                    ?? pageConfiguration.Profile.ContentSelectors.Source,
                contentMethod,
                errorPageStatus,
                disposition,
                warnings,
                metadata,
                language,
                boilerplate,
                completeness);
        }

        return result;
    }

    private sealed record DryRunPageAnalysis(
        int MeaningfulCharacterCount,
        int MeaningfulWordCount,
        double LinkDensity,
        double Confidence,
        string? TemplateId,
        string TitleSource,
        IReadOnlyList<string> TitleEvidence,
        string? MatchedRuleProfile,
        string ContentSelectorOrMethod,
        string ErrorPageStatus,
        PageDispositionDecision Disposition,
        IReadOnlyList<string> Warnings,
        AuthorDateMetadataResult Metadata,
        LanguageClassificationResult Language,
        BoilerplateDetectionResult Boilerplate,
        ContentCompletenessResult Completeness);

    private static ContentCandidateSelectionSource GetSelectionSource(string? method)
    {
        if (string.Equals(method, "configured-selector", StringComparison.OrdinalIgnoreCase))
            return ContentCandidateSelectionSource.ConfiguredSelector;
        if (string.Equals(method, "discovered-template", StringComparison.OrdinalIgnoreCase))
            return ContentCandidateSelectionSource.DiscoveredTemplate;
        if (string.Equals(method, "generic-fallback", StringComparison.OrdinalIgnoreCase))
            return ContentCandidateSelectionSource.GenericFallback;
        if (!string.IsNullOrWhiteSpace(method) &&
            !string.Equals(method, "none", StringComparison.OrdinalIgnoreCase))
            return ContentCandidateSelectionSource.ConfiguredSelector;
        return ContentCandidateSelectionSource.None;
    }

    private static double GetMetadataConfidence(AuthorDateMetadataResult? metadata) =>
        metadata?.Confidence switch
        {
            MetadataConfidenceCategory.High => 0.90,
            MetadataConfidenceCategory.Medium => 0.65,
            MetadataConfidenceCategory.Low => 0.35,
            _ => 0.35
        };

    private static IReadOnlyList<string> BuildMeaningfulComponents(string sourceRelativePath)
    {
        var directory = Path.GetDirectoryName(sourceRelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(directory))
            return Array.Empty<string>();

        return directory.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries)
            .Reverse()
            .ToArray();
    }

    private static Dictionary<string, int> BuildTotals(
        IReadOnlyCollection<DryRunPageState> pages)
    {
        var totals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["pages"] = pages.Count
        };
        foreach (var statusGroup in pages
                     .GroupBy(page => page.ProposedAction, StringComparer.OrdinalIgnoreCase))
        {
            totals[statusGroup.Key] = statusGroup.Count();
        }
        return totals;
    }

    private static string? FindAbsolutePath(
        WebsiteHtmlFileInventory inventory,
        string sourceRelativePath)
    {
        return inventory.HtmlFiles
            .FirstOrDefault(file =>
                string.Equals(file.SourceRelativePath, sourceRelativePath,
                    OperatingSystem.IsWindows()
                        ? StringComparison.OrdinalIgnoreCase
                        : StringComparison.Ordinal))
            ?.AbsolutePath;
    }

    private static string? ComputeSourceFingerprint(string? absolutePath)
    {
        if (absolutePath is null || !File.Exists(absolutePath))
            return null;
        return FingerprintHelper.ComputeFullFingerprint(File.ReadAllBytes(absolutePath));
    }

    private static Dictionary<string, string> ReadEstablishedNames(
        PathSafetyValidator pathSafety,
        DiscoveredWebsite website)
    {
        var manifest = ReadPerSiteManifest(pathSafety, website);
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
            var manifest = ManifestSerializer.DeserializePerSiteManifest(File.ReadAllText(manifestPath));
            if (manifest is null)
                return null;
            var validation = ManifestBuilder.ValidatePerSiteManifest(manifest);
            return validation.IsValid ? manifest : null;
        }
        catch
        {
            return null;
        }
    }
}
