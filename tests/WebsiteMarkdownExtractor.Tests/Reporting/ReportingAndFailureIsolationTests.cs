using WebsiteMarkdownExtractor.Reporting;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Reporting;

public sealed class ReportingAndFailureIsolationTests
{
    [Fact]
    public void ReportWriterWritesJsonCsvAndMarkdownUnderExtractorDirectory()
    {
        using var fixture = new ReportFixture();
        var report = new ConversionReport
        {
            ReportVersion = "1",
            ProcessingMode = "extract",
            SourceSite = "church.example",
            OutputDirectory = "church.example",
            Pages = new[]
            {
                new PageReportEntry
                {
                    SourceSite = "church.example",
                    RelativeSourcePath = "pages/baptism.html",
                    Status = "converted",
                    DetectedTitle = "Baptism",
                    FinalFilename = "Baptism",
                    MeaningfulCharacterCount = 100,
                    MeaningfulWordCount = 20,
                    Confidence = 0.95,
                    Warnings = new[] { "one warning" }
                }
            },
            Totals = new Dictionary<string, int> { ["converted"] = 1 }
        };

        var directory = Path.Combine(fixture.OutputRoot, "church.example");
        var result = new ReportWriter(fixture.PathSafety).WriteConversionReport(directory, report);

        Assert.Equal(3, result.WrittenPaths.Count);
        Assert.True(File.Exists(Path.Combine(directory, ".extractor", "conversion-report.json")));
        Assert.True(File.Exists(Path.Combine(directory, ".extractor", "conversion-report.csv")));
        Assert.True(File.Exists(Path.Combine(directory, ".extractor", "conversion-report.md")));

        var json = File.ReadAllText(result.Paths["json"]);
        Assert.Contains("\"source_site\"", json);
        Assert.Contains("\"relative_source_path\"", json);
        Assert.Contains("\"meaningful_character_count\"", json);
    }

    [Fact]
    public void ReportWriterWritesCollectionReportsWithTotals()
    {
        using var fixture = new ReportFixture();
        var report = new CollectionReport
        {
            ReportVersion = "1",
            ProcessingMode = "extract",
            Websites = new[] { "church.example" },
            Pages = Array.Empty<PageReportEntry>(),
            Totals = new Dictionary<string, int>
            {
                ["websites"] = 1,
                ["pages"] = 0
            }
        };

        var result = new ReportWriter(fixture.PathSafety)
            .WriteCollectionReport(fixture.OutputRoot, report);

        Assert.Equal(3, result.WrittenPaths.Count);
        var markdown = File.ReadAllText(result.Paths["md"]);
        Assert.Contains("# Collection Report", markdown);
        Assert.Contains("## Totals", markdown);
        Assert.Contains("- websites: 1", markdown);
    }

    [Fact]
    public void ReportWriterRejectsDestinationOutsideOutputRoot()
    {
        using var fixture = new ReportFixture();
        var outside = Path.Combine(fixture.Root, "outside");
        var report = new CollectionReport
        {
            ReportVersion = "1",
            ProcessingMode = "analyze",
            Websites = Array.Empty<string>(),
            Pages = Array.Empty<PageReportEntry>(),
            Totals = new Dictionary<string, int>()
        };

        Assert.Throws<PathSafetyException>(() =>
            new ReportWriter(fixture.PathSafety).WriteCollectionReport(outside, report));
    }

    [Fact]
    public void CsvEscapesCommasQuotesAndNewlines()
    {
        using var fixture = new ReportFixture();
        var report = new ConversionReport
        {
            ReportVersion = "1",
            ProcessingMode = "extract",
            SourceSite = "church.example",
            OutputDirectory = "church.example",
            Pages = new[]
            {
                new PageReportEntry
                {
                    SourceSite = "church.example",
                    RelativeSourcePath = "one.html",
                    Status = "needs-review",
                    DetectedTitle = "Title, \"quoted\"\ncontinued",
                    MeaningfulCharacterCount = 1,
                    MeaningfulWordCount = 1
                }
            },
            Totals = new Dictionary<string, int> { ["needs-review"] = 1 }
        };

        var result = new ReportWriter(fixture.PathSafety).WriteConversionReport(
            Path.Combine(fixture.OutputRoot, "church.example"),
            report);

        var csv = File.ReadAllText(result.Paths["csv"]);
        Assert.Contains("\"Title, \"\"quoted\"\"\ncontinued\"", csv);
    }

    [Fact]
    public void StructuredLoggerWritesNormalAndVerboseLines()
    {
        using var fixture = new ReportFixture();
        var console = new StringWriter();
        var logPath = Path.Combine(fixture.OutputRoot, ".extractor", "logs", "collection.log");
        var logger = new StructuredLogger(
            console,
            fixture.PathSafety,
            logPath,
            verbose: true);

        logger.Log(LogLevel.Normal, "websites discovered: 1");
        logger.Log(LogLevel.Verbose, "selector match: article");

        Assert.Contains("NORMAL", console.ToString());
        Assert.Contains("VERBOSE", console.ToString());
        Assert.True(File.Exists(logPath));
        Assert.Contains("websites discovered: 1", File.ReadAllText(logPath));
        Assert.Contains("selector match: article", File.ReadAllText(logPath));
    }

    [Fact]
    public void VerboseLoggerSuppressesVerboseOutputByDefault()
    {
        var console = new StringWriter();
        var logger = new StructuredLogger(console);

        logger.Log(LogLevel.Normal, "normal");
        logger.Log(LogLevel.Verbose, "verbose");

        Assert.Contains("normal", console.ToString());
        Assert.DoesNotContain("verbose", console.ToString());
    }

    [Fact]
    public async Task PageFailureIsIsolatedAndOtherPagesContinue()
    {
        var runner = new FailureIsolationRunner();

        var results = await runner.RunAsync(
            new[] { "good", "bad", "other" },
            ProcessingFailureScope.Page,
            (item, _) => item == "bad"
                ? Task.FromException<string>(new InvalidOperationException("page failed"))
                : Task.FromResult(item));

        Assert.True(results[0].Succeeded);
        Assert.False(results[1].Succeeded);
        Assert.True(results[2].Succeeded);
        Assert.Equal(ProcessingFailureScope.Page, results[1].Failure!.Scope);
    }

    [Fact]
    public async Task TemplateFailureRoutesAffectedPagesForReview()
    {
        var runner = new FailureIsolationRunner();

        var results = await runner.RunAsync(
            new[] { "template-a", "template-b" },
            ProcessingFailureScope.Template,
            (item, _) => item == "template-a"
                ? Task.FromException<string>(new InvalidOperationException("template failure"))
                : Task.FromResult(item));

        Assert.False(results[0].Succeeded);
        Assert.True(results[1].Succeeded);
        Assert.Equal("template-a", results[0].Failure!.Item);
    }

    [Fact]
    public async Task WebsiteFailureDoesNotStopUnrelatedWebsites()
    {
        var runner = new FailureIsolationRunner();

        var results = await runner.RunAsync(
            new[] { "site-a", "site-b" },
            ProcessingFailureScope.Website,
            (item, _) => item == "site-a"
                ? Task.FromException<string>(new IOException("site unreadable"))
                : Task.FromResult(item));

        Assert.False(results[0].Succeeded);
        Assert.True(results[1].Succeeded);
        Assert.Equal(ProcessingFailureScope.Website, results[0].Failure!.Scope);
    }

    [Fact]
    public async Task GlobalSafetyFailureStopsProcessing()
    {
        var runner = new FailureIsolationRunner();

        await Assert.ThrowsAsync<GlobalSafetyException>(() =>
            runner.RunAsync(
                new[] { "unsafe" },
                ProcessingFailureScope.Page,
                (_, _) => Task.FromException<string>(
                    new GlobalSafetyException("unsafe source/output overlap"))));
    }

    [Fact]
    public async Task CancellationStopsProcessing()
    {
        using var controller = new BoundedProcessingController(2);
        controller.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.RunAsync(async cancellation =>
            {
                await Task.Delay(10, cancellation);
                return "completed";
            }));
    }

    [Fact]
    public async Task ConcurrencyIsBoundedAndResultsRemainInputOrdered()
    {
        using var controller = new BoundedProcessingController(2);
        var active = 0;
        var peak = 0;
        var tasks = Enumerable.Range(0, 8).Select(async index =>
        {
            return await controller.RunAsync(async cancellation =>
            {
                var current = Interlocked.Increment(ref active);
                peak = Math.Max(peak, current);
                await Task.Delay(10, cancellation);
                Interlocked.Decrement(ref active);
                return index;
            });
        });

        var results = await Task.WhenAll(tasks);

        Assert.True(peak <= 2);
        Assert.Equal(Enumerable.Range(0, 8), results);
    }

    [Fact]
    public void SuccessIsLoggedOnlyAfterAtomicWriteCompletes()
    {
        using var fixture = new ReportFixture();
        var console = new StringWriter();
        var writer = new AtomicOutputWriter(fixture.PathSafety);
        var destination = Path.Combine(fixture.OutputRoot, "page.md");
        var logger = new StructuredLogger(console);

        var write = writer.WriteUtf8Text(destination, "complete");
        if (write.WasWritten)
            logger.WriteSuccess(write.DestinationPath, "write completed");

        Assert.True(File.Exists(destination));
        Assert.Contains("write completed", console.ToString());
    }

    [Fact]
    public async Task FailureCountAndCompletionCountRemainExplicit()
    {
        var runner = new FailureIsolationRunner();
        var results = await runner.RunAsync(
            new[] { "one", "two", "three" },
            ProcessingFailureScope.Page,
            (item, _) => item == "two"
                ? Task.FromException<string>(new IOException("read failed"))
                : Task.FromResult(item));

        var succeeded = results.Count(result => result.Succeeded);
        var failed = results.Count(result => !result.Succeeded);

        Assert.Equal(2, succeeded);
        Assert.Equal(1, failed);
    }

    private sealed class ReportFixture : IDisposable
    {
        public string Root { get; } =
            Path.Combine(Path.GetTempPath(), $"WebsiteMarkdownExtractor.ReportTests-{Guid.NewGuid():N}");
        public string SourceRoot { get; }
        public string OutputRoot { get; }
        public PathSafetyValidator PathSafety { get; }

        public ReportFixture()
        {
            Directory.CreateDirectory(Root);
            SourceRoot = Directory.CreateDirectory(Path.Combine(Root, "source")).FullName;
            OutputRoot = Directory.CreateDirectory(Path.Combine(Root, "output")).FullName;
            PathSafety = new PathSafetyValidator(SourceRoot, OutputRoot);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
