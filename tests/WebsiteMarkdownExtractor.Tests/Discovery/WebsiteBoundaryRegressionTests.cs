using System.Text.Json;
using WebsiteMarkdownExtractor.Commands;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class WebsiteBoundaryRegressionTests
{
    private const string Page = "<html><head><title>T</title></head><body><p>Some readable text.</p></body></html>";

    private static string HomePage(string host, params string[] externalHosts) =>
        $"""
        <html><head><title>Home</title>
        <link rel="canonical" href="https://{host}/">
        <meta property="og:url" content="https://{host}/"></head>
        <body>{string.Join("", externalHosts.Select(h => $"<a href=\"https://{h}/a\">x</a><a href=\"https://{h}/b\">y</a>"))}
        <a href="https://{host}/about/">About</a><p>Welcome text for the site.</p></body></html>
        """;

    private static ExtractorConfiguration Config() => new()
    {
        ConfigVersion = YamlConfigurationLoader.SupportedConfigVersion
    };

    private static CollectionDiscoveryResult Discover(Fixture fixture) =>
        new WebsiteDiscoveryService().Discover(fixture.Source, Config());

    [Fact]
    public void WordPressPermalinkArchiveIsOneWebsiteWithItsBoundaryAtTheRoot()
    {
        using var fixture = new Fixture();
        fixture.Write("index.html", HomePage("gjcoc.us", "facebook.com"));
        for (var i = 0; i < 25; i++)
            fixture.Write($"post-{i}/index.html", Page);
        fixture.Write("wp-admin/index.html", Page);
        fixture.Write("about-us/link-back/_http_/gjcoc.us/index.html", HomePage("gjcoc.us"));

        var result = Discover(fixture);

        var website = Assert.Single(result.Websites);
        Assert.Equal(".", website.SourceDirectory);
        Assert.Contains("gjcoc.us", website.Hostnames);
        Assert.False(website.IsAmbiguous);
        Assert.Empty(result.Trace.Conflicts.Where(conflict => !conflict.Resolved));
        Assert.Contains(result.Trace.Conflicts, conflict =>
            conflict.OverlapType == OverlapTypes.NestedContentDirectory);

        var html = new HtmlFileDiscoveryService().Discover(
            result, new PathSafetyValidator(fixture.Source, fixture.Output));
        Assert.True(html.IsValid);
        Assert.Equal(28, html.Websites.Single().HtmlFiles.Count);
        Assert.DoesNotContain(html.Diagnostics, d =>
            d.Message.Contains("source boundary overlaps", StringComparison.Ordinal));
    }

    [Fact]
    public void ChurchOfChristStyleFlatArchiveStaysOneWebsite()
    {
        using var fixture = new Fixture();
        fixture.Write("index.html", HomePage("church.example", "ext-one.example", "ext-two.example"));
        fixture.Write("articles/index.html", Page);
        fixture.Write("articles/2020/index.html", Page);
        fixture.Write("sermons.htm", Page);

        var result = Discover(fixture);

        var website = Assert.Single(result.Websites);
        Assert.Equal(".", website.SourceDirectory);
        Assert.DoesNotContain("ext-one.example", website.Hostnames);
        Assert.False(website.IsAmbiguous);
    }

    [Fact]
    public void GenuinelySeparateWebsitesUnderACollectionStaySeparate()
    {
        using var fixture = new Fixture();
        fixture.Write("alpha.example/index.html", HomePage("alpha.example"));
        fixture.Write("alpha.example/about/index.html", Page);
        fixture.Write("beta.example/index.html", HomePage("beta.example"));
        fixture.Write("gamma/index.html", Page);

        var result = Discover(fixture);

        Assert.Equal(
            new[] { "alpha.example", "beta.example", "gamma" },
            result.Websites.Select(site => site.SourceDirectory).OrderBy(x => x, StringComparer.Ordinal));
        Assert.All(result.Websites, site => Assert.False(site.IsAmbiguous));
        Assert.Empty(result.Trace.Conflicts.Where(conflict => !conflict.Resolved));
    }

    [Fact]
    public void WwwAndApexHostnamesSharingOneRootMergeIntoOneWebsite()
    {
        using var fixture = new Fixture();
        fixture.Write("site/index.html", HomePage("example.org"));
        fixture.Write("site/page.html", """
            <html><head><link rel="canonical" href="https://www.example.org/page.html"></head>
            <body><p>Text</p></body></html>
            """);

        var result = Discover(fixture);

        var website = Assert.Single(result.Websites);
        Assert.Equal("site", website.SourceDirectory);
        Assert.Contains("example.org", website.Hostnames);
        Assert.False(website.IsAmbiguous);
        Assert.Empty(result.Trace.Conflicts.Where(conflict => !conflict.Resolved));
    }

    [Fact]
    public void MirroredHostnameDirectoryInsideItsOwnWebsiteIsAnAliasNotASecondWebsite()
    {
        using var fixture = new Fixture();
        fixture.Write("index.html", HomePage("mirror.example"));
        fixture.Write("deep/_http_/mirror.example/index.html", HomePage("mirror.example"));

        var result = Discover(fixture);

        var website = Assert.Single(result.Websites);
        Assert.Equal(".", website.SourceDirectory);
        Assert.Contains(result.Trace.Conflicts, conflict =>
            conflict.Resolved && conflict.OverlapType == OverlapTypes.HostnameAlias);
    }

    [Fact]
    public void GenuinelyDifferentHostNestedInsideAWebsiteIsPreservedAsUnresolved()
    {
        using var fixture = new Fixture();
        fixture.Write("index.html", HomePage("main.example"));
        fixture.Write("archive/other.example/index.html", HomePage("other.example"));

        var result = Discover(fixture);

        Assert.Contains(result.Trace.Conflicts, conflict => !conflict.Resolved);
        Assert.Contains(result.Websites, site => site.IsAmbiguous);
        Assert.Contains(result.Websites, site => site.SourceDirectory == "archive/other.example");

        var html = new HtmlFileDiscoveryService().Discover(
            result, new PathSafetyValidator(fixture.Source, fixture.Output));
        Assert.True(html.IsValid);
        Assert.False(html.HasFatalErrors);
        var parent = Assert.Single(html.ProcessableWebsites);
        Assert.Equal(".", parent.Website.SourceDirectory);
        Assert.Equal(WebsiteProcessingDisposition.Partial, parent.Disposition);
        var excluded = Assert.Single(parent.ExcludedBoundaries);
        Assert.Equal("archive/other.example", excluded.RelativeDirectory);
        Assert.Equal(1, excluded.ExcludedHtmlFileCount);
        Assert.DoesNotContain(parent.HtmlFiles, f => f.SourceRelativePath.StartsWith("archive/other.example", StringComparison.OrdinalIgnoreCase));
        var nested = Assert.Single(html.WithheldWebsites);
        Assert.Equal("archive/other.example", nested.Website.SourceDirectory);
        Assert.Empty(nested.HtmlFiles);
        Assert.Contains(html.Diagnostics, d =>
            !d.IsError && d.Message.Contains("source boundary overlaps", StringComparison.Ordinal));
    }

    [Fact]
    public void ExplicitConfigurationDirectoryNestedInsideAnotherWebsiteIsNotAbsorbed()
    {
        using var fixture = new Fixture();
        fixture.Write("index.html", HomePage("main.example"));
        fixture.Write("sub/index.html", Page);
        var configuration = Config();
        configuration.Websites.Add(new WebsiteConfiguration
        {
            Name = "sub-site",
            Match = new WebsiteMatchConfiguration { SourceDirectories = new List<string> { "sub" } },
            Output = new WebsiteOutputConfiguration { DirectoryName = "sub-site" }
        });

        var result = new WebsiteDiscoveryService().Discover(fixture.Source, configuration);

        Assert.Contains(result.Websites, site => site.SourceDirectory == "sub");
        Assert.Contains(result.Trace.Conflicts, conflict => !conflict.Resolved);
    }

    [Fact]
    public void ReportDescribesCandidatesConflictsAndFinalWebsites()
    {
        using var fixture = new Fixture();
        fixture.Write("index.html", HomePage("main.example"));
        fixture.Write("archive/other.example/index.html", HomePage("other.example"));
        fixture.Write("about/index.html", Page);

        var result = Discover(fixture);
        var html = new HtmlFileDiscoveryService().Discover(
            result, new PathSafetyValidator(fixture.Source, fixture.Output));
        var report = DiscoveryReportService.Build(result, html);

        Assert.NotEqual(DiscoveryReportStatus.Completed, report.Status);
        Assert.True(report.ShouldPersist);
        Assert.Equal(fixture.Source, report.SourceCollectionRoot);
        Assert.Equal(report.Summary.CandidateCount, report.Candidates.Count);
        Assert.Equal(report.Summary.BoundaryConflictCount, report.Conflicts.Count);
        Assert.Contains(report.Candidates, c =>
            c.Status == CandidateStatus.Rejected && c.RelativeSourceDirectories.Contains("about") &&
            c.Reason.Length > 0 && c.Evidence.Count > 0);
        Assert.All(report.Candidates, c => Assert.False(string.IsNullOrEmpty(c.Reason)));
        var unresolved = Assert.Single(report.Conflicts.Where(c => !c.Resolved));
        Assert.NotEmpty(unresolved.FirstCandidate.PhysicalSourceDirectories);
        Assert.NotEmpty(unresolved.SecondCandidate.PhysicalSourceDirectories);
        Assert.False(string.IsNullOrEmpty(unresolved.Evidence));
        Assert.Equal(report.FinalWebsites.Count, result.Websites.Count);
        Assert.NotEmpty(report.HtmlDiscoverySkipped);
        Assert.Empty(report.Errors);
        Assert.Equal(DiscoveryReportStatus.Partial, report.Status);
        var excluded = Assert.Single(report.ExcludedDirectories);
        Assert.Equal("archive/other.example", excluded.RelativeDirectory);
        Assert.Equal(1, excluded.ExcludedHtmlFileCount);
        Assert.Equal(1, report.Summary.WebsitesPartial);
        Assert.Equal(1, report.Summary.WebsitesWithheld);
        Assert.Equal(1, report.Summary.WithheldHtmlFiles);
        Assert.Equal("partial", report.FinalWebsites.Single(w => w.RelativeSourceDirectories.Contains(".")).Disposition);
    }

    [Fact]
    public void ReportWrittenOnlyToOutputRootAndSourceIsUntouchedOnFailure()
    {
        using var fixture = new Fixture();
        fixture.Write("index.html", HomePage("main.example"));
        fixture.Write("archive/other.example/index.html", HomePage("other.example"));
        var before = fixture.SnapshotSource();

        var result = Discover(fixture);
        var safety = new PathSafetyValidator(fixture.Source, fixture.Output);
        var html = new HtmlFileDiscoveryService().Discover(result, safety);
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        DiscoveryReportService.Publish(result, html, safety, stdout, stderr);

        var path = Path.Combine(fixture.Output, DiscoveryReport.FileName);
        Assert.True(File.Exists(path));
        Assert.Equal(before, fixture.SnapshotSource());
        Assert.Empty(Directory.EnumerateFiles(fixture.Source, DiscoveryReport.FileName, SearchOption.AllDirectories));
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal("partial", json.RootElement.GetProperty("status").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("excluded_directories").GetArrayLength());
        Assert.Contains("discovery-report.json", stderr.ToString() + stdout.ToString());
        Assert.Contains("other.example", stderr.ToString() + stdout.ToString());
    }

    [Fact]
    public async Task DryRunProcessesParentAndReportsExcludedUnresolvedDirectory()
    {
        using var fixture = new Fixture();
        fixture.Write("index.html", HomePage("main.example"));
        fixture.Write("archive/other.example/index.html", HomePage("other.example"));
        var config = Path.Combine(fixture.Root, "extractor.yaml");
        File.WriteAllText(config, "configVersion: 1\n");
        var before = fixture.SnapshotSource();
        var stdout = new StringWriter();
        var stderr = new StringWriter();

        var exit = await new DryRunCommand().RunAsync(
            new[] { "--source", fixture.Source, "--output", fixture.Output, "--config", config },
            stdout, stderr);

        Assert.Equal(0, exit);
        Assert.True(File.Exists(Path.Combine(fixture.Output, DiscoveryReport.FileName)));
        Assert.Contains("Boundary partitioning", stdout.ToString());
        Assert.Contains("archive/other.example", stdout.ToString());
        Assert.DoesNotContain(
            Directory.EnumerateFiles(fixture.Output, "*", SearchOption.AllDirectories),
            file => file.EndsWith(".md", StringComparison.OrdinalIgnoreCase) &&
                    !file.Contains(".extractor", StringComparison.OrdinalIgnoreCase) &&
                    !file.Contains("report", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(before, fixture.SnapshotSource());
        var overlapLines = stderr.ToString()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Count(line => line.Contains("source boundary overlaps", StringComparison.Ordinal));
        Assert.True(overlapLines <= 2, $"Overlap warning should be deduplicated, saw {overlapLines}.");
    }

    [Fact]
    public async Task DryRunOfResolvedArchiveWritesReportAndProceedsWithOneWebsite()
    {
        using var fixture = new Fixture();
        fixture.Write("index.html", HomePage("gjcoc.us"));
        fixture.Write("one/index.html", Page);
        fixture.Write("two/index.html", Page);
        var config = Path.Combine(fixture.Root, "extractor.yaml");
        File.WriteAllText(config, "configVersion: 1\n");
        var stdout = new StringWriter();

        var exit = await new DryRunCommand().RunAsync(
            new[] { "--source", fixture.Source, "--output", fixture.Output, "--config", config },
            stdout, new StringWriter());

        Assert.Equal(0, exit);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.Output, DiscoveryReport.FileName)));
        Assert.Equal("completed", json.RootElement.GetProperty("status").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("summary").GetProperty("website_count").GetInt32());
        Assert.Equal(3, json.RootElement.GetProperty("summary").GetProperty("html_files_discovered").GetInt32());
        Assert.Equal(0, json.RootElement.GetProperty("summary").GetProperty("unresolved_conflict_count").GetInt32());
        Assert.Contains("Discovery report:", stdout.ToString());
        Assert.Empty(Directory.EnumerateFiles(fixture.Output, "*.md", SearchOption.AllDirectories)
            .Where(p => !p.Contains(".extractor", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AnalyzeCanWriteDiagnosticsToAnExplicitSeparateDirectoryOnly()
    {
        using var fixture = new Fixture();
        fixture.Write("index.html", HomePage("main.example"));
        fixture.Write("archive/other.example/index.html", HomePage("other.example"));
        var config = Path.Combine(fixture.Root, "extractor.yaml");
        File.WriteAllText(config, "configVersion: 1\n");

        await new AnalyzeCommand().RunAsync(
            new[] { "--source", fixture.Source, "--config", config, "--diagnostics-output", fixture.Output },
            new StringWriter(), new StringWriter());
        Assert.True(File.Exists(Path.Combine(fixture.Output, DiscoveryReport.FileName)));

        var insideSource = Path.Combine(fixture.Source, "diag");
        var exit = await new AnalyzeCommand().RunAsync(
            new[] { "--source", fixture.Source, "--config", config, "--diagnostics-output", insideSource },
            new StringWriter(), new StringWriter());
        Assert.False(Directory.Exists(insideSource));
        Assert.Empty(Directory.EnumerateFiles(fixture.Source, DiscoveryReport.FileName, SearchOption.AllDirectories));
        _ = exit;
    }

    [Fact]
    public void DistinctCollapsesRepeatedMessagesWithACount()
    {
        var messages = DiscoveryReportService.Distinct(new[] { "a", "a", "a", "b" }).ToList();

        Assert.Equal(2, messages.Count);
        Assert.Contains("a (x3)", messages[0]);
        Assert.Equal("b", messages[1]);
    }

    private sealed class Fixture : IDisposable
    {
        public string Root { get; } = Path.Combine(
            Path.GetTempPath(), $"WebsiteMarkdownExtractor.BoundaryTests-{Guid.NewGuid():N}");
        public string Source => Path.Combine(Root, "source");
        public string Output => Path.Combine(Root, "output");

        public Fixture() => Directory.CreateDirectory(Source);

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
