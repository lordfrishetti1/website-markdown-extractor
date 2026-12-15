using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Commands;

public sealed class AnalyzeCommand
{
    private readonly YamlConfigurationLoader _loader;
    private readonly ConfigurationValidator _validator;
    private readonly WebsiteDiscoveryService _websiteDiscovery;
    private readonly HtmlFileDiscoveryService _htmlDiscovery;
    private readonly HtmlDocumentLoader _htmlLoader;
    private readonly TemplateDiscoveryService _templateDiscovery;
    private readonly ContentCandidateScoringService _candidateScoring;
    private readonly ErrorPageClassifier _errorClassifier;
    private readonly PageTitleDetectionService _titleDetector;
    private readonly PageConfigurationResolver _configurationResolver;

    public AnalyzeCommand(
        YamlConfigurationLoader? loader = null,
        ConfigurationValidator? validator = null)
    {
        _loader = loader ?? new YamlConfigurationLoader();
        _validator = validator ?? new ConfigurationValidator();
        _websiteDiscovery = new WebsiteDiscoveryService();
        _htmlDiscovery = new HtmlFileDiscoveryService();
        _htmlLoader = new HtmlDocumentLoader();
        _templateDiscovery = new TemplateDiscoveryService();
        _candidateScoring = new ContentCandidateScoringService();
        _errorClassifier = new ErrorPageClassifier();
        _titleDetector = new PageTitleDetectionService();
        _configurationResolver = new PageConfigurationResolver();
    }

    public async Task<int> RunAsync(
        string[] args,
        TextWriter standardOutput,
        TextWriter standardError,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(standardOutput);
        ArgumentNullException.ThrowIfNull(standardError);

        var diagnosticsOutput = args.Length == 6 &&
                                string.Equals(args[4], "--diagnostics-output", StringComparison.Ordinal) &&
                                !string.IsNullOrWhiteSpace(args[5])
            ? args[5]
            : null;
        if ((args.Length != 4 && diagnosticsOutput is null) ||
            args.Length < 4 ||
            !string.Equals(args[0], "--source", StringComparison.Ordinal) ||
            !string.Equals(args[2], "--config", StringComparison.Ordinal))
        {
            standardError.WriteLine(
                "Usage: WebsiteMarkdownExtractor analyze --source <path> --config <path> [--diagnostics-output <path>]");
            return 2;
        }

        var sourceArgument = args[1];
        var configArgument = args[3];

        try
        {
            if (!Directory.Exists(sourceArgument))
            {
                standardError.WriteLine(
                    $"Source root must exist and be a directory: {sourceArgument}");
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

            var diagnosticsSafety = diagnosticsOutput is null
                ? null
                : new PathSafetyValidator(sourceRoot, diagnosticsOutput);
            var collection = _websiteDiscovery.Discover(sourceRoot, configuration);
            if (!collection.IsValid)
            {
                DiscoveryReportService.Publish(collection, null, diagnosticsSafety, standardOutput, standardError);
                foreach (var message in DiscoveryReportService.Distinct(
                             collection.Diagnostics.Where(item => item.IsError).Select(item => item.Message)))
                    standardError.WriteLine(message);
                return 1;
            }

            standardOutput.WriteLine("Analyze mode");
            standardOutput.WriteLine($"Source root: {sourceRoot}");
            standardOutput.WriteLine($"Websites discovered: {collection.Websites.Count}");
            foreach (var diagnostic in collection.Diagnostics)
            {
                standardOutput.WriteLine(
                    diagnostic.IsError
                        ? $"Error: {diagnostic.Message}"
                        : $"Discovery: {diagnostic.Message}");
            }

            if (collection.Websites.Count == 0)
            {
                foreach (var diagnostic in collection.Diagnostics)
                    standardOutput.WriteLine($"Warning: {diagnostic.Message}");
                standardOutput.WriteLine("HTML files discovered: 0");
                standardOutput.WriteLine("Templates discovered: 0");
                standardOutput.WriteLine("Low-confidence or review pages: 0");
                return 0;
            }

            var htmlDiscovery = _htmlDiscovery.Discover(collection);
            DiscoveryReportService.Publish(collection, htmlDiscovery, diagnosticsSafety, standardOutput, standardError);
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

            var htmlFileCount = htmlDiscovery.ProcessableWebsites.Sum(inventory =>
                inventory.HtmlFiles.Count(file => file.IsReadable));
            standardOutput.WriteLine($"HTML files discovered: {htmlFileCount}");
            DiscoveryReportService.WritePartitionSummary(htmlDiscovery, standardOutput);

            var templateCount = 0;
            var lowConfidenceCount = 0;
            var errorPageCount = 0;
            var candidateReviewCount = 0;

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
                templateCount += templates.Templates.Count;

                foreach (var diagnostic in templates.Diagnostics.Where(item =>
                             item.IsError || item.RequiresReview))
                {
                    lowConfidenceCount++;
                    standardOutput.WriteLine(
                        $"Review: {inventory.Website.Name}: {diagnostic.SourceRelativePath ?? "website"}: {diagnostic.Message}");
                }

                foreach (var page in loadedPages
                             .OrderBy(item => item.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(item => item.SourceRelativePath, StringComparer.Ordinal))
                {
                    if (page.Document is null)
                        continue;

                    DiscoveredTemplate? discoveredTemplate = templates.Templates.FirstOrDefault(template =>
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

                    var candidateSelection = _candidateScoring.Select(
                        page.Document,
                        pageConfiguration,
                        discoveredTemplate);

                    if (candidateSelection.NeedsReview)
                    {
                        candidateReviewCount++;
                        lowConfidenceCount++;
                    }

                    var classification = _errorClassifier.Classify(
                        page.SourceRelativePath,
                        page.Document,
                        configuration,
                        candidateSelection,
                        page.Diagnostics
                            .Select(diagnostic => new HtmlDecodingDiagnostic(
                                diagnostic.Message,
                                diagnostic.IsError,
                                diagnostic.RequiresReview))
                            .ToArray(),
                        discoveredTemplate);

                    if (classification.Kind is
                        PageClassificationKind.ErrorPage or
                        PageClassificationKind.Empty or
                        PageClassificationKind.Placeholder or
                        PageClassificationKind.RedirectOnly or
                        PageClassificationKind.ChromeOnly or
                        PageClassificationKind.Interstitial)
                        errorPageCount++;

                    if (classification.RequiresReview ||
                        classification.Confidence is PageConfidenceCategory.Low)
                    {
                        lowConfidenceCount++;
                    }

                    var title = _titleDetector.Detect(
                        templates,
                        loadedPages,
                        page,
                        classification,
                        candidateSelection,
                        pageConfiguration);

                    if (title.RequiresReview)
                        lowConfidenceCount++;
                }

                standardOutput.WriteLine(
                    $"Website: {inventory.Website.Name}");
                standardOutput.WriteLine(
                    $"  Output directory: {inventory.Website.OutputDirectoryName}");
                standardOutput.WriteLine(
                    $"  HTML files: {inventory.HtmlFiles.Count}");
                standardOutput.WriteLine(
                    $"  Templates: {templates.Templates.Count}");
                standardOutput.WriteLine(
                    $"  Ambiguous: {(inventory.Website.IsAmbiguous ? "yes" : "no")}");
            }

            standardOutput.WriteLine($"Templates discovered: {templateCount}");
            standardOutput.WriteLine($"Error or non-content pages: {errorPageCount}");
            standardOutput.WriteLine($"Candidate review pages: {candidateReviewCount}");
            standardOutput.WriteLine($"Low-confidence or review pages: {lowConfidenceCount}");
            return 0;
        }
        catch (OperationCanceledException)
        {
            standardError.WriteLine("Analyze mode was cancelled.");
            return 4;
        }
        catch (ConfigurationLoadException exception)
        {
            standardError.WriteLine(
                new ConfigurationDiagnostic(
                    exception.SourceName,
                    exception.Section,
                    exception.Property,
                    exception.Message));
            return 1;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or PathSafetyException)
        {
            standardError.WriteLine($"Analyze mode could not safely inspect the source: {exception.Message}");
            return 1;
        }
    }

}
