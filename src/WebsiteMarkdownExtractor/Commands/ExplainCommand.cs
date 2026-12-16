using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Naming;
using WebsiteMarkdownExtractor.Reporting;
using WebsiteMarkdownExtractor.Reruns;
using WebsiteMarkdownExtractor.Safety;
using WebsiteMarkdownExtractor.Markdown;
using AngleSharp.Html.Dom;

namespace WebsiteMarkdownExtractor.Commands;

public sealed class ExplainCommand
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
            !string.Equals(args[2], "--config", StringComparison.Ordinal) ||
            !string.Equals(args[4], "--page", StringComparison.Ordinal))
        {
            standardError.WriteLine(
                "Usage: WebsiteMarkdownExtractor explain --source <path> --config <path> --page <path>");
            return 2;
        }

        var sourceArgument = args[1];
        var configArgument = args[3];
        var pageArgument = args[5];

        try
        {
            if (!Directory.Exists(sourceArgument))
            {
                standardError.WriteLine($"Source root must exist and be a directory: {sourceArgument}");
                return 1;
            }

            var sourceRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceArgument));
            var configuration = _loader.Load(configArgument);
            var validation = _validator.Validate(configuration, configArgument);
            if (!validation.IsValid)
            {
                foreach (var diagnostic in validation.Errors)
                    standardError.WriteLine(diagnostic);
                return 1;
            }

            var collection = _websiteDiscovery.Discover(sourceRoot, configuration);
            if (!collection.IsValid)
            {
                DiscoveryReportService.Publish(collection, null, null, standardOutput, standardError);
                foreach (var message in DiscoveryReportService.Distinct(
                             collection.Diagnostics.Where(item => item.IsError).Select(item => item.Message)))
                    standardError.WriteLine(message);
                return 1;
            }

            var htmlDiscovery = _htmlDiscovery.Discover(collection);
            if (htmlDiscovery.HasFatalErrors)
            {
                DiscoveryReportService.Publish(collection, htmlDiscovery, null, standardOutput, standardError);
                foreach (var message in DiscoveryReportService.Distinct(
                             htmlDiscovery.Diagnostics.Where(item => item.IsError).Select(item => item.Message)))
                    standardError.WriteLine(message);
                return 1;
            }

            var normalizedRequest = NormalizePageRequest(sourceRoot, pageArgument);
            var match = FindRequestedPage(htmlDiscovery, normalizedRequest);
            if (match is null)
            {
                var excludedReason = DiscoveryReportService.DescribeBoundaryExclusion(htmlDiscovery, normalizedRequest);
                standardError.WriteLine(excludedReason ??
                    $"Page was not found in the source collection: {pageArgument}");
                return 1;
            }

            var inventory = match.Value.Inventory;
            var file = match.Value.File;
            var loadedPages = new List<HtmlDocumentLoadResult>();

            foreach (var candidateFile in inventory.HtmlFiles
                         .OrderBy(item => item.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(item => item.SourceRelativePath, StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                loadedPages.Add(await _htmlLoader.LoadAsync(
                    candidateFile,
                    inventory.Website,
                    configuration,
                    cancellationToken));
            }

            var templates = _templateDiscovery.Discover(inventory, loadedPages);
            var page = loadedPages.FirstOrNull(candidate =>
                string.Equals(candidate.SourceRelativePath, file.SourceRelativePath,
                    OperatingSystem.IsWindows()
                        ? StringComparison.OrdinalIgnoreCase
                        : StringComparison.Ordinal));

            if (page is null)
            {
                standardError.WriteLine($"Page could not be loaded: {file.SourceRelativePath}");
                return 1;
            }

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

            var candidates = page.Document is null
                ? null
                : _candidateScoring.Select(
                    page.Document,
                    pageConfiguration,
                    discoveredTemplate);
            if (candidates is null)
            {
                throw new InvalidOperationException(
                    $"Page '{page.SourceRelativePath}' has no parsed document for explanation.");
            }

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
            var boilerplate = new BoilerplateDetectionService().Detect(
                templates,
                loadedPages,
                page,
                classification,
                candidates,
                pageConfiguration);
            var metadata = new MetadataExtractionService().Extract(
                (IHtmlDocument)page.Document!,
                pageConfiguration);
            var language = new LanguageDetectionService().Detect(page.Document!);
            var assetEvidence = Array.Empty<string>();
            string converterMarkdown = string.Empty;
            IReadOnlyList<TableRetentionInfo> converterTables = Array.Empty<TableRetentionInfo>();
            var qualityDiagnostics = new List<string>();
            if (classification.RequiresReview)
            {
                qualityDiagnostics.Add("review:error-page-classification");
            }
            if (candidates.NeedsReview)
            {
                qualityDiagnostics.Add("review:content-candidate");
            }
            if (language.RequiresReview)
            {
                qualityDiagnostics.Add("review:language-detection");
            }
            if (boilerplate.RequiresReview)
            {
                qualityDiagnostics.Add("review:boilerplate-detection");
            }
            if (page.AbsoluteSourcePath is not null)
            {
                var converter = new MarkdownConverter();
                converterMarkdown = converter.Convert(
                    (IHtmlDocument)page.Document!,
                    new AssetResolutionContext
                    {
                        SourceRoot = sourceRoot,
                        SourceHtmlPath = page.AbsoluteSourcePath
                    },
                    configuration.Defaults.MissingImageAction,
                    configuration.Defaults.PreserveImages);
                converterTables = converter.TableConversions;
                assetEvidence = converter.AssetReferences
                    .Select(asset => asset.ToDiagnosticString())
                    .ToArray();
            }

            var disposition = new PageDispositionDecisionService().Decide(
                candidates ?? new ContentCandidateSelectionResult(
                    Array.Empty<ScoredContentCandidate>(),
                    Array.Empty<ScoredContentCandidate>(),
                    ContentCandidateSelectionSource.None,
                    0,
                    true,
                    Array.Empty<string>()),
                classification,
                language,
                configuration.Defaults.LanguageFilter);
            var confidenceModel = ConfidenceModelFactory.Create(
                candidates?.Confidence,
                candidates?.Source ?? ContentCandidateSelectionSource.None,
                disposition.Kind,
                MetadataConfidenceToDouble(metadata.Confidence),
                language.Confidence,
                outputValid: null,
                completeness: ConfidenceModelFactory.CreateCompleteness(
                    new ContentCompletenessService().Evaluate(
                        page.Document!,
                        candidates ?? new ContentCandidateSelectionResult(
                            Array.Empty<ScoredContentCandidate>(),
                            Array.Empty<ScoredContentCandidate>(),
                            ContentCandidateSelectionSource.None,
                            0,
                            true,
                            Array.Empty<string>()),
                        boilerplate,
                        configuration.Defaults.MinimumContentCharacters)),
                structure: ConfidenceModelFactory.CreateStructure(
                    new StructuralFidelityService().Evaluate(
                        (IHtmlDocument)page.Document!,
                        converterMarkdown,
                        converterTables)),
                dispositionReason: disposition.Reason,
                processingState: "inspect-only");

            var titleText = title.Title ?? "document";
            var filename = _filenameSanitizer.SanitizeFilename(titleText);
            var finalFilename = Path.GetFileNameWithoutExtension(filename) + ".md";

            var namingEntries = BuildNamingEntries(
                inventory.Website.Name,
                templates,
                loadedPages,
                configuration,
                titleText,
                file.SourceRelativePath);
            var detector = new CollisionDetector();
            var resolver = new CollisionResolver(detector, _filenameSanitizer);
            var namingPlan = new NamingPlanner(detector, resolver)
                .CreateNamingPlan(inventory.Website.Name, namingEntries);
            var namingEntry = namingPlan.GetEntry(file.SourceRelativePath);
            if (namingEntry?.FinalBaseName is not null)
                finalFilename = namingEntry.FinalBaseName + ".md";

            var rerunDecision = new RerunPlanner().Plan(new RerunInputs(
                SourceExists: true,
                CurrentSourceFingerprint: null,
                ManifestSourceFingerprint: null,
                ManifestOutputFingerprint: null,
                PreserveEstablishedNames: configuration.Defaults.PreserveEstablishedNames,
                DeleteMissingOutputs: configuration.Defaults.DeleteMissingOutputs,
                RerunPolicy: configuration.Defaults.RerunPolicy,
                ModifiedOutputAction: configuration.Defaults.ModifiedOutputAction,
                MissingSourceAction: configuration.Defaults.MissingSourceAction,
                OwnershipStatus: null,
                OutputExists: null));

            var explanation = new PageExplanation
            {
                SourceRelativePath = file.SourceRelativePath,
                Website = inventory.Website.Name,
                MatchedProfile = FindMatchedProfile(configuration, pageConfiguration),
                MatchingRules = pageConfiguration.MatchingRules,
                ConfigurationPrecedence = BuildPrecedence(pageConfiguration),
                TemplateId = discoveredTemplate?.TemplateId,
                WebsiteDiscoveryEvidence = inventory.Website.Evidence
                    .Select(evidence => $"{evidence.Type}: {evidence.Detail}")
                    .ToArray(),
                CandidateContentContainers = candidates?.Candidates
                    .Select(candidate => new CandidateExplanation(
                        candidate.ElementPath,
                        candidate.MatchedSelector,
                        candidate.Score,
                        candidate.Confidence,
                        candidate.Evidence
                            .Select(evidence => $"{evidence.Name}: {evidence.Description}")
                            .ToArray()))
                    .ToArray() ?? Array.Empty<CandidateExplanation>(),
                SelectedContentContainers = candidates?.SelectedCandidates
                    .Select(candidate => candidate.ElementPath)
                    .ToArray() ?? Array.Empty<string>(),
                SelectedTitle = title.Title,
                TitleSource = title.Source.ToString(),
                TitleEvidence = title.Evidence
                    .Select(item => $"{item.Source}: {item.Description}")
                    .ToArray(),
                ExcludedElements = pageConfiguration.Profile.ExcludeSelectors.Value
                    .ToArray(),
                BoilerplateDecisions = boilerplate.Decisions
                    .Select(decision =>
                        $"{decision.Disposition}:{decision.Confidence}:{decision.ElementPath}:{string.Join("|", decision.Evidence.Select(item => item.Signal))}")
                    .ToArray(),
                TableConversions = Array.Empty<string>(),
                SanitizationDecisions = Array.Empty<string>(),
                OutputQualityValid = true,
                OutputQualityRequiresReview = classification.RequiresReview ||
                                           candidates!.NeedsReview ||
                                           language.RequiresReview ||
                                           boilerplate.RequiresReview ||
                                           metadata.RequiresReview,
                OutputQualityDiagnostics = qualityDiagnostics,
                Author = metadata.Author,
                PublicationDate = metadata.PublicationDate,
                ModificationDate = metadata.ModificationDate,
                OriginalDateText = metadata.OriginalDateText,
                Category = metadata.Category,
                MetadataEvidence = metadata.Evidence
                    .Select(item => $"{item.Category}/{item.Signal}/{item.Confidence}: {item.Description}")
                    .ToArray(),
                DetectedLanguage = language.PrimaryLanguage.ToString(),
                MissingImages = assetEvidence
                    .Where(item => item.StartsWith("LocalMissing:", StringComparison.Ordinal) ||
                                   item.StartsWith("Malformed:", StringComparison.Ordinal))
                    .Select(item => item)
                    .ToArray(),
                AssetReferences = assetEvidence,
                ErrorPageEvidence = classification.Evidence
                    .Select(evidence => $"{evidence.Category}/{evidence.Signal}: {evidence.Description}")
                    .ToArray(),
                ExtractionConfidence = ExplainConfidence(
                    candidates?.Confidence,
                    classification.Confidence,
                    classification.RequiresReview),
                ProposedOutputFilename = finalFilename,
                CollisionResolution = namingEntry is null
                    ? "none"
                    : namingEntry.ResolutionMethod?.ToString() ??
                      (namingEntry.CollisionGroupId is null ? "clean-title" : "collision"),
                RerunState = rerunDecision.ReportCode,
                Warnings = BuildWarnings(page, candidates, classification, title),
                ConfidenceModel = confidenceModel,
                DispositionReason = disposition.Reason,
                ProcessingState = "inspect-only"
            };

            WriteExplanation(standardOutput, explanation);
            return 0;
        }
        catch (OperationCanceledException)
        {
            standardError.WriteLine("Explain mode was cancelled.");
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
            standardError.WriteLine($"Explain mode could not safely inspect the page: {exception.Message}");
            return 1;
        }
    }

    private (WebsiteHtmlFileInventory Inventory, DiscoveredHtmlFile File)? FindRequestedPage(
        HtmlFileDiscoveryResult discovery,
        string normalizedRequest)
    {
        foreach (var inventory in discovery.Websites)
        {
            foreach (var file in inventory.HtmlFiles)
            {
                var relative = file.SourceRelativePath.Replace('\\', '/');
                if (string.Equals(relative, normalizedRequest,
                        OperatingSystem.IsWindows()
                            ? StringComparison.OrdinalIgnoreCase
                            : StringComparison.Ordinal))
                    return (inventory, file);

                if (relative.EndsWith("/" + normalizedRequest,
                        OperatingSystem.IsWindows()
                            ? StringComparison.OrdinalIgnoreCase
                            : StringComparison.Ordinal))
                    return (inventory, file);
            }
        }
        return null;
    }

    private static string NormalizePageRequest(string sourceRoot, string pageArgument)
    {
        var normalized = pageArgument.Replace('\\', '/').TrimStart('/');
        if (!Path.IsPathRooted(pageArgument))
            return normalized;

        var relative = Path.GetRelativePath(sourceRoot, pageArgument).Replace('\\', '/');
        return relative.StartsWith("../", StringComparison.Ordinal) ? normalized : relative;
    }

    private static IReadOnlyList<PageNamingEntry> BuildNamingEntries(
        string sourceSite,
        WebsiteTemplateDiscoveryResult templates,
        IReadOnlyList<HtmlDocumentLoadResult> loadedPages,
        ExtractorConfiguration configuration,
        string selectedTitle,
        string requestedSourceHtml)
    {
        var entries = new List<PageNamingEntry>();
        foreach (var page in loadedPages
                     .Where(page => page.Document is not null && page.IsSuccessful)
                     .OrderBy(page => page.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(page => page.SourceRelativePath, StringComparer.Ordinal))
        {
            var pageTitle = string.Equals(page.SourceRelativePath, requestedSourceHtml,
                OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal)
                ? selectedTitle
                : new PageTitleDetectionService()
                    .Detect(
                        templates,
                        loadedPages,
                        page,
                        new ErrorPageClassifier().Classify(
                            page.SourceRelativePath,
                            page.Document,
                            configuration))
                    .Title ?? "document";

            var sanitized = new FilenameSanitizer().SanitizeFilename(pageTitle);
            entries.Add(new PageNamingEntry
            {
                SourceSite = sourceSite,
                SourceHtml = page.SourceRelativePath,
                Title = pageTitle,
                SanitizedBaseName = Path.GetFileNameWithoutExtension(sanitized),
                MeaningfulPathComponents = BuildMeaningfulComponents(page.SourceRelativePath)
            });
        }
        return entries;
    }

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

    private static string? FindMatchedProfile(
        ExtractorConfiguration configuration,
        PageConfigurationResolution resolution)
    {
        if (resolution.Status != ConfigurationResolutionStatus.Resolved)
            return null;

        var matched = resolution.Profile.ContentSelectors.Source;
        if (matched.StartsWith("profile:", StringComparison.OrdinalIgnoreCase))
            return matched["profile:".Length..];
        if (resolution.Website?.Profile is not null)
            return resolution.Website.Profile;
        return null;
    }

    private static IReadOnlyList<string> BuildPrecedence(
        PageConfigurationResolution resolution)
    {
        var precedence = new List<string>
        {
            "global defaults",
            "profile inheritance",
            "website profile",
            "website rules",
            "exact/path override",
            "template rule",
            "content selector"
        };

        if (resolution.Status != ConfigurationResolutionStatus.Resolved)
            precedence.Add(resolution.Status.ToString());
        precedence.AddRange(resolution.MatchingRules);
        return precedence;
    }

    private static string ExplainConfidence(
        double? candidateConfidence,
        PageConfidenceCategory pageCategory,
        bool requiresReview)
    {
        if (requiresReview || pageCategory == PageConfidenceCategory.Low)
            return "low";
        if (candidateConfidence is >= 0.75 &&
            pageCategory == PageConfidenceCategory.High)
            return "high";
        if (pageCategory == PageConfidenceCategory.Rejected)
            return "rejected";
        return "medium";
    }

    private static double MetadataConfidenceToDouble(MetadataConfidenceCategory confidence) =>
        confidence switch
        {
            MetadataConfidenceCategory.High => 0.90,
            MetadataConfidenceCategory.Medium => 0.65,
            _ => 0.35
        };

    private static IReadOnlyList<string> BuildWarnings(
        HtmlDocumentLoadResult page,
        ContentCandidateSelectionResult? candidates,
        ErrorPageClassificationResult classification,
        PageTitleDetectionResult title)
    {
        var warnings = new List<string>();
        warnings.AddRange(page.Diagnostics.Select(diagnostic => diagnostic.Message));
        if (candidates is not null)
            warnings.AddRange(candidates.Diagnostics);
        warnings.AddRange(classification.Diagnostics);
        warnings.AddRange(title.Diagnostics);
        if (title.RequiresReview)
            warnings.Add("Title detection requires review.");
        if (candidates?.NeedsReview == true)
            warnings.Add("Content candidate selection requires review.");
        if (candidates?.Source == ContentCandidateSelectionSource.GenericFallback &&
            !candidates.NeedsReview &&
            classification.Kind == PageClassificationKind.Content &&
            !classification.IsRejected)
            warnings.Add("Generic fallback is ready because independent content evidence selected a candidate and no decisive error signal was found.");
        return warnings.Distinct(StringComparer.Ordinal).ToArray();
    }

    private static void WriteExplanation(TextWriter output, PageExplanation explanation)
    {
        output.WriteLine("Page Explanation");
        output.WriteLine($"Website: {explanation.Website}");
        output.WriteLine($"Source-relative path: {explanation.SourceRelativePath}");
        output.WriteLine($"Rule/profile: {explanation.MatchedProfile ?? "(none)"}");
        if (explanation.MatchingRules.Count == 0)
            output.WriteLine("Matched rule: (none)");
        foreach (var rule in explanation.MatchingRules)
            output.WriteLine($"Matched rule: {rule}");
        output.WriteLine("Configuration precedence:");
        foreach (var precedence in explanation.ConfigurationPrecedence)
            output.WriteLine($"  - {precedence}");
        output.WriteLine($"Template ID: {explanation.TemplateId ?? "(none)"}");
        output.WriteLine("Website-discovery evidence:");
        foreach (var evidence in explanation.WebsiteDiscoveryEvidence)
            output.WriteLine($"  - {evidence}");
        output.WriteLine("Candidate content containers:");
        foreach (var candidate in explanation.CandidateContentContainers)
        {
            output.WriteLine(
                $"  - {candidate.ElementPath}; selector={candidate.MatchedSelector ?? "(none)"}; " +
                $"score={candidate.Score:F4}; confidence={candidate.Confidence:F4}");
            foreach (var evidence in candidate.Evidence)
                output.WriteLine($"    - {evidence}");
        }
        output.WriteLine("Selected content containers:");
        foreach (var selected in explanation.SelectedContentContainers)
            output.WriteLine($"  - {selected}");
        output.WriteLine($"Selected title: {explanation.SelectedTitle ?? "(none)"}");
        output.WriteLine($"Title source: {explanation.TitleSource ?? "(none)"}");
        output.WriteLine("Exclusions:");
        foreach (var excluded in explanation.ExcludedElements)
            output.WriteLine($"  - {excluded}");
        output.WriteLine("Boilerplate decisions:");
        foreach (var decision in explanation.BoilerplateDecisions)
            output.WriteLine($"  - {decision}");
        output.WriteLine($"Author: {explanation.Author ?? "(none)"}");
        output.WriteLine($"Publication date: {explanation.PublicationDate ?? "(none)"}");
        output.WriteLine($"Modification date: {explanation.ModificationDate ?? "(none)"}");
        output.WriteLine($"Original date text: {explanation.OriginalDateText ?? "(none)"}");
        output.WriteLine($"Category: {explanation.Category ?? "(none)"}");
        output.WriteLine("Title evidence:");
        foreach (var evidence in explanation.TitleEvidence)
            output.WriteLine($"  - {evidence}");
        output.WriteLine("Metadata evidence:");
        foreach (var evidence in explanation.MetadataEvidence)
            output.WriteLine($"  - {evidence}");
        output.WriteLine($"Detected language: {explanation.DetectedLanguage ?? "(unknown)"}");
        output.WriteLine("Missing images:");
        foreach (var missing in explanation.MissingImages)
            output.WriteLine($"  - {missing}");
        output.WriteLine("Asset references:");
        foreach (var asset in explanation.AssetReferences)
            output.WriteLine($"  - {asset}");
        output.WriteLine("Error-page evidence:");
        foreach (var evidence in explanation.ErrorPageEvidence)
            output.WriteLine($"  - {evidence}");
        output.WriteLine($"Extraction confidence: {explanation.ExtractionConfidence}");
        output.WriteLine($"Confidence model: {explanation.ConfidenceModel.ModelVersion}");
        output.WriteLine($"Selection source: {explanation.ConfidenceModel.SelectionSource}");
        output.WriteLine($"Selection confidence status: {explanation.ConfidenceModel.Selection.Status}");
        output.WriteLine($"Completeness status: {explanation.ConfidenceModel.Completeness.Status}");
        output.WriteLine($"Completeness retention: {explanation.ConfidenceModel.Completeness.Confidence?.ToString("P0") ?? "(not-measured)"}");
        foreach (var evidence in explanation.ConfidenceModel.Completeness.Evidence)
            output.WriteLine($"  - completeness:{evidence}");
        output.WriteLine($"Structural fidelity status: {explanation.ConfidenceModel.Structure.Status}");
        foreach (var evidence in explanation.ConfidenceModel.Structure.Evidence)
            output.WriteLine($"  - structure:{evidence}");
        output.WriteLine($"Disposition: {explanation.ConfidenceModel.Disposition}");
        output.WriteLine($"Disposition reason: {explanation.DispositionReason ?? "(none)"}");
        output.WriteLine($"Processing state: {explanation.ProcessingState ?? "(unknown)"}");
        output.WriteLine($"Proposed output filename: {explanation.ProposedOutputFilename}");
        output.WriteLine($"Collision resolution: {explanation.CollisionResolution}");
        output.WriteLine($"Rerun state: {explanation.RerunState}");
        output.WriteLine("Warnings:");
        foreach (var warning in explanation.Warnings)
            output.WriteLine($"  - {warning}");
    }
}

internal static class EnumerableExtensions
{
    public static T? FirstOrNull<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        where T : class =>
        source.FirstOrDefault(predicate);
}
