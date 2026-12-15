using System.Text.Json;
using WebsiteMarkdownExtractor.Commands;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class PartialBoundaryProcessingTests
{
    private static string Article(string marker) =>
        $"<html><head><title>{marker} article</title></head><body><h1>{marker} article</h1>" +
        string.Concat(Enumerable.Range(0, 6).Select(i =>
            $"<p>{marker} paragraph {i}. This is a substantial historical paragraph about congregational history, " +
            "written as ordinary prose with plenty of words so that it clearly qualifies as meaningful readable content.</p>")) +
        "</body></html>";

    private static string Home(string host, string marker) =>
        $"<html><head><title>{marker} home</title><link rel=\"canonical\" href=\"https://{host}/\">" +
        $"<meta property=\"og:url\" content=\"https://{host}/\"></head><body><h1>{marker} home</h1>" +
        string.Concat(Enumerable.Range(0, 6).Select(i =>
            $"<p>{marker} welcome paragraph {i}. A long stretch of ordinary readable prose describing the congregation " +
            "and its history in sufficient detail to be considered meaningful content by the analyzer.</p>")) +
        "</body></html>";

    private static ExtractorConfiguration Config() => new()
    {
        ConfigVersion = YamlConfigurationLoader.SupportedConfigVersion
    };

    private static void BuildCollection(Fixture fixture)
    {
        fixture.Write("alpha.example/index.html", Home("alpha.example", "ALPHAMARK"));
        fixture.Write("alpha.example/history.html", Article("ALPHAMARK"));
        fixture.Write("beta.example/index.html", Home("beta.example", "BETAMARK"));
        fixture.Write("beta.example/history.html", Article("BETAMARK"));
        fixture.Write("gamma.example/index.html", Home("gamma.example", "GAMMAMARK"));
        fixture.Write("gamma.example/history.html", Article("GAMMAMARK"));
        fixture.Write("gamma.example/archive/other.example/index.html", Home("other.example", "NESTEDMARK"));
        fixture.Write("gamma.example/archive/other.example/deep/page.html", Article("NESTEDMARK"));
    }

    private static HtmlFileDiscoveryResult Discover(Fixture fixture)
    {
        var collection = new WebsiteDiscoveryService().Discover(fixture.Source, Config());
        return new HtmlFileDiscoveryService().Discover(
            collection, new PathSafetyValidator(fixture.Source, fixture.Output));
    }

    private static string[] Args(Fixture fixture) =>
        new[] { "--source", fixture.Source, "--output", fixture.Output, "--config", fixture.ConfigPath };

    private static IEnumerable<string> MarkdownFiles(Fixture fixture) =>
        Directory.Exists(fixture.Output)
            ? Directory.EnumerateFiles(fixture.Output, "*.md", SearchOption.AllDirectories)
                .Where(path => !path.Contains(".extractor", StringComparison.OrdinalIgnoreCase) &&
                               !path.Contains("report", StringComparison.OrdinalIgnoreCase))
            : Enumerable.Empty<string>();

    [Fact]
    public void UnresolvedNestedDirectoryIsExcludedFromParentWithoutBlockingOtherWebsites()
    {
        using var fixture = new Fixture();
        BuildCollection(fixture);

        var html = Discover(fixture);

        Assert.True(html.IsValid);
        Assert.False(html.HasFatalErrors);
        Assert.Equal(
            new[] { "alpha.example", "beta.example", "gamma.example" },
            html.ProcessableWebsites.Select(item => item.Website.SourceDirectory).OrderBy(x => x, StringComparer.Ordinal));
        var gamma = html.ProcessableWebsites.Single(item => item.Website.SourceDirectory == "gamma.example");
        Assert.Equal(WebsiteProcessingDisposition.Partial, gamma.Disposition);
        Assert.Equal(2, gamma.HtmlFiles.Count);
        Assert.All(gamma.HtmlFiles, file =>
            Assert.DoesNotContain("other.example", file.SourceRelativePath, StringComparison.OrdinalIgnoreCase));
        var excluded = Assert.Single(gamma.ExcludedBoundaries);
        Assert.Equal("gamma.example/archive/other.example", excluded.RelativeDirectory);
        Assert.Equal(2, excluded.ExcludedHtmlFileCount);
        Assert.Equal(2, excluded.ExcludedHtmlFiles.Count);
        var nested = Assert.Single(html.WithheldWebsites);
        Assert.Empty(nested.HtmlFiles);
        Assert.Equal(2, nested.WithheldHtmlFileCount);
    }

    [Fact]
    public void EveryHtmlFileHasAtMostOneOwnerAcrossAllWebsites()
    {
        using var fixture = new Fixture();
        BuildCollection(fixture);

        var html = Discover(fixture);

        var owned = html.Websites.SelectMany(item => item.HtmlFiles)
            .Select(file => file.SourceRelativePath)
            .ToArray();
        Assert.Equal(owned.Length, owned.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(6, owned.Length);
    }

    [Fact]
    public void ExclusionsAreDeterministicAcrossRuns()
    {
        using var fixture = new Fixture();
        BuildCollection(fixture);

        string Describe(HtmlFileDiscoveryResult result) => string.Join(
            "|",
            result.Websites.Select(item =>
                $"{item.Website.SourceDirectory}:{item.Disposition}:{item.HtmlFiles.Count}:" +
                string.Join(",", item.ExcludedBoundaries.Select(e => e.RelativeDirectory))));

        Assert.Equal(Describe(Discover(fixture)), Describe(Discover(fixture)));
    }

    [Fact]
    public void SiblingDirectoriesSharingANamePrefixAreNotTreatedAsNested()
    {
        using var fixture = new Fixture();
        fixture.Write("site/index.html", Home("site.example", "SITEMARK"));
        fixture.Write("site2/index.html", Home("site2.example", "SITE2MARK"));

        var html = Discover(fixture);

        Assert.Equal(2, html.ProcessableWebsites.Count);
        Assert.All(html.Websites, item =>
        {
            Assert.Equal(WebsiteProcessingDisposition.Full, item.Disposition);
            Assert.Empty(item.ExcludedBoundaries);
        });
    }

    [Fact]
    public void NestedExclusionMatchesDirectoryNamesCaseInsensitively()
    {
        using var fixture = new Fixture();
        BuildCollection(fixture);
        var collection = new WebsiteDiscoveryService().Discover(fixture.Source, Config());
        var html = new HtmlFileDiscoveryService().Discover(
            collection, new PathSafetyValidator(fixture.Source, fixture.Output));
        var gamma = html.ProcessableWebsites.Single(item => item.Website.SourceDirectory == "gamma.example");

        var message = DiscoveryReportService.DescribeBoundaryExclusion(
            html, "GAMMA.example/ARCHIVE/Other.Example/deep/page.html");

        Assert.NotNull(message);
        Assert.Contains("withheld", message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(gamma.ExcludedBoundaries);
    }

    [Fact]
    public void ReportDescribesDispositionsExclusionsAndProcessingSummary()
    {
        using var fixture = new Fixture();
        BuildCollection(fixture);
        var collection = new WebsiteDiscoveryService().Discover(fixture.Source, Config());
        var html = new HtmlFileDiscoveryService().Discover(
            collection, new PathSafetyValidator(fixture.Source, fixture.Output));

        var report = DiscoveryReportService.Build(collection, html);

        Assert.Equal(DiscoveryReportStatus.Partial, report.Status);
        Assert.Equal(2, report.Summary.WebsitesFull);
        Assert.Equal(1, report.Summary.WebsitesPartial);
        Assert.Equal(1, report.Summary.WebsitesWithheld);
        Assert.Equal(6, report.Summary.EligibleHtmlFiles);
        Assert.Equal(2, report.Summary.ExcludedHtmlFiles);
        var excluded = Assert.Single(report.ExcludedDirectories);
        Assert.Equal("gamma.example", report.FinalWebsites.Single(w => w.Disposition == "partial").Name.Length > 0
            ? excluded.ParentWebsite
            : string.Empty);
        Assert.Equal(2, excluded.ExcludedHtmlFiles.Count);
        Assert.False(string.IsNullOrWhiteSpace(excluded.Reason));
        Assert.False(report.Processing.ZeroOutput);
        Assert.Equal("not-run", report.Processing.ExtractionStatus);
    }

    [Fact]
    public async Task ExtractProcessesUnambiguousWebsitesAndNeverConvertsExcludedFiles()
    {
        using var fixture = new Fixture();
        BuildCollection(fixture);
        var before = fixture.SnapshotSource();
        var stdout = new StringWriter();

        var exit = await new ExtractCommand().RunAsync(Args(fixture), stdout, new StringWriter());

        Assert.Equal(0, exit);
        var written = MarkdownFiles(fixture).ToArray();
        Assert.NotEmpty(written);
        var text = string.Join("\n", written.Select(File.ReadAllText));
        Assert.Contains("ALPHAMARK", text);
        Assert.Contains("BETAMARK", text);
        Assert.Contains("GAMMAMARK", text);
        Assert.DoesNotContain("NESTEDMARK", text);
        Assert.Contains("Boundary partitioning", stdout.ToString());
        Assert.Equal(before, fixture.SnapshotSource());

        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.Output, DiscoveryReport.FileName)));
        var processing = json.RootElement.GetProperty("processing");
        Assert.Equal("partial", processing.GetProperty("extraction_status").GetString());
        Assert.True(processing.GetProperty("pages_written").GetInt32() > 0);
        Assert.False(processing.GetProperty("zero_output").GetBoolean());
    }

    [Fact]
    public async Task SecondExtractionCreatesNoDuplicatesAndDoesNotRewriteUnchangedMarkdown()
    {
        using var fixture = new Fixture();
        BuildCollection(fixture);
        Assert.Equal(0, await new ExtractCommand().RunAsync(Args(fixture), new StringWriter(), new StringWriter()));
        var first = MarkdownFiles(fixture).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var stamps = first.ToDictionary(path => path, path => File.GetLastWriteTimeUtc(path));
        await Task.Delay(50);

        Assert.Equal(0, await new ExtractCommand().RunAsync(Args(fixture), new StringWriter(), new StringWriter()));

        var second = MarkdownFiles(fixture).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(first, second);
        Assert.All(second, path => Assert.Equal(stamps[path], File.GetLastWriteTimeUtc(path)));
    }

    [Fact]
    public async Task ExtractReportsZeroOutputWhenEveryWebsiteIsWithheld()
    {
        using var fixture = new Fixture();
        fixture.Write("batch/page-a.html", "<link rel=\"canonical\" href=\"https://alpha.example/page-a\">" + Article("A"));
        fixture.Write("batch/page-b.html", "<link rel=\"canonical\" href=\"https://beta.example/page-b\">" + Article("B"));
        var before = fixture.SnapshotSource();
        var stderr = new StringWriter();

        var exit = await new ExtractCommand().RunAsync(Args(fixture), new StringWriter(), stderr);

        Assert.Equal(1, exit);
        Assert.Contains("Zero-output", stderr.ToString());
        Assert.Empty(MarkdownFiles(fixture));
        Assert.Equal(before, fixture.SnapshotSource());
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.Output, DiscoveryReport.FileName)));
        Assert.True(json.RootElement.GetProperty("processing").GetProperty("zero_output").GetBoolean());
    }

    [Fact]
    public async Task ExplainRefusesPagesInsideExcludedDirectoriesWithAnExplanation()
    {
        using var fixture = new Fixture();
        BuildCollection(fixture);
        var stderr = new StringWriter();

        var exit = await new ExplainCommand().RunAsync(
            new[]
            {
                "--source", fixture.Source, "--config", fixture.ConfigPath,
                "--page", "gamma.example/archive/other.example/deep/page.html"
            },
            new StringWriter(), stderr);

        Assert.NotEqual(0, exit);
        Assert.Contains("withheld", stderr.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DryRunAndExtractAgreeOnWhichPagesAreEligible()
    {
        using var fixture = new Fixture();
        BuildCollection(fixture);
        var dryOut = new StringWriter();
        Assert.Equal(0, await new DryRunCommand().RunAsync(Args(fixture), dryOut, new StringWriter()));
        var extractOut = new StringWriter();
        Assert.Equal(0, await new ExtractCommand().RunAsync(Args(fixture), extractOut, new StringWriter()));

        string Partition(StringWriter writer) => string.Join(
            "\n",
            writer.ToString().Split('\n').Select(l => l.Trim())
                .Where(l => l.StartsWith("Boundary partitioning", StringComparison.Ordinal) ||
                            l.StartsWith("Excluded from", StringComparison.Ordinal) ||
                            l.StartsWith("Withheld", StringComparison.Ordinal)));

        Assert.NotEmpty(Partition(dryOut));
        Assert.Equal(Partition(dryOut), Partition(extractOut));
        Assert.Empty(MarkdownFiles(fixture).Where(path =>
            File.ReadAllText(path).Contains("NESTEDMARK", StringComparison.Ordinal)));

        var analyzeOut = new StringWriter();
        Assert.Equal(0, await new AnalyzeCommand().RunAsync(
            new[] { "--source", fixture.Source, "--config", fixture.ConfigPath },
            analyzeOut, new StringWriter()));
        Assert.Contains("HTML files discovered: 6", analyzeOut.ToString());
    }

    private sealed class Fixture : IDisposable
    {
        public string Root { get; } = Path.Combine(
            Path.GetTempPath(), $"WebsiteMarkdownExtractor.PartialTests-{Guid.NewGuid():N}");
        public string Source => Path.Combine(Root, "source");
        public string Output => Path.Combine(Root, "output");
        public string ConfigPath => Path.Combine(Root, "extractor.yaml");

        public Fixture()
        {
            Directory.CreateDirectory(Source);
            File.WriteAllText(ConfigPath, "configVersion: 1\n");
        }

        public void Write(string relativePath, string content)
        {
            var path = Path.Combine(Source, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        public string SnapshotSource() => string.Join(
            "|",
            Directory.EnumerateFileSystemEntries(Source, "*", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => File.Exists(p) ? $"{p}:{File.ReadAllText(p).GetHashCode()}" : p));

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
