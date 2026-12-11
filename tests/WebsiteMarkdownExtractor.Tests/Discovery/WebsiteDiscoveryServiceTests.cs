using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class WebsiteDiscoveryServiceTests
{
    private readonly WebsiteDiscoveryService _service = new();

    [Fact]
    public void DiscoversMultipleWebsitesWithoutCombiningTheirEvidence()
    {
        using var fixture = new CollectionFixture();
        fixture.Write("church.org/index.html", """
            <html><head><link rel="canonical" href="https://church.org/"></head>
            <body><a href="https://church.org/about">About</a></body></html>
            """);
        fixture.Write("example.net/index.htm", """
            <html><head><meta property="og:url" content="https://example.net/"></head></html>
            """);

        var result = _service.Discover(fixture.Root);

        Assert.True(result.IsValid);
        Assert.Equal(2, result.Websites.Count);
        var church = Assert.Single(result.Websites.Where(site => site.SourceDirectory == "church.org"));
        var example = Assert.Single(result.Websites.Where(site => site.SourceDirectory == "example.net"));
        Assert.Contains("church.org", church.Hostnames);
        Assert.Contains("example.net", example.Hostnames);
        Assert.Contains(church.Evidence, evidence => evidence.Type == WebsiteEvidenceType.HostnameDirectory);
        Assert.Contains(church.Evidence, evidence => evidence.Type == WebsiteEvidenceType.CanonicalUrl);
        Assert.Contains(example.Evidence, evidence => evidence.Type == WebsiteEvidenceType.OpenGraphUrl);
        Assert.NotEqual(church.OutputDirectoryName, example.OutputDirectoryName);
        Assert.All(result.Websites, site => Assert.InRange(site.Confidence, 0, 1));
    }

    [Fact]
    public void DiscoversNestedHostnameDirectoriesButNotTheirGroupingFolder()
    {
        using var fixture = new CollectionFixture();
        fixture.Write("Project One/church.org/index.html", "<html><body></body></html>");
        fixture.Write("old-download/www.archive.example.com/index.html", "<html><body></body></html>");

        var result = _service.Discover(fixture.Root);

        Assert.Equal(2, result.Websites.Count);
        Assert.Contains(result.Websites, site => site.SourceDirectory == "Project One/church.org");
        Assert.Contains(result.Websites, site => site.SourceDirectory == "old-download/www.archive.example.com");
        Assert.DoesNotContain(result.Websites, site => site.SourceDirectory is "Project One" or "old-download");
    }

    [Fact]
    public void TreatsACollectionRootIndexAsAProvisionalWebsiteWhenNoStrongerBoundaryExists()
    {
        using var fixture = new CollectionFixture();
        fixture.Write("index.html", "<html><body><h1>Archive home</h1></body></html>");

        var result = _service.Discover(fixture.Root);
        var website = Assert.Single(result.Websites);

        Assert.Equal(".", website.SourceDirectory);
        Assert.Contains(website.Evidence, evidence => evidence.Type == WebsiteEvidenceType.RootIndex);
        Assert.True(website.IsProvisional);
        Assert.InRange(website.Confidence, 0, 1);
    }

    [Fact]
    public void MarksASingleHostnameDirectorySignalProvisionalForReview()
    {
        using var fixture = new CollectionFixture();
        fixture.Write("downloads/church.org/page.html", "<html><body>Page</body></html>");

        var result = _service.Discover(fixture.Root);
        var website = Assert.Single(result.Websites);

        Assert.Equal("downloads/church.org", website.SourceDirectory);
        Assert.Single(website.Evidence);
        Assert.Equal(WebsiteEvidenceType.HostnameDirectory, website.Evidence[0].Type);
        Assert.True(website.IsProvisional);
    }

    [Fact]
    public void UsesCanonicalOpenGraphBaseAndInternalLinkSignalsForNestedPages()
    {
        using var fixture = new CollectionFixture();
        fixture.Write("downloads/site-a/page-one.html", """
            <html><head>
              <link rel="canonical" href="https://site-a.example/page-one">
              <meta property="og:url" content="https://site-a.example/page-one">
              <base href="https://site-a.example/">
            </head><body><a href="https://site-a.example/page-two">Next</a></body></html>
            """);
        fixture.Write("downloads/site-a/page-two.html", """
            <html><head><link rel="canonical" href="https://site-a.example/page-two"></head>
            <body><a href="https://site-a.example/page-one">Back</a></body></html>
            """);

        var result = _service.Discover(fixture.Root);
        var website = Assert.Single(result.Websites);

        Assert.Equal("downloads/site-a", website.SourceDirectory);
        Assert.Contains("site-a.example", website.Hostnames);
        Assert.Contains(website.Evidence, evidence => evidence.Type == WebsiteEvidenceType.CanonicalUrl);
        Assert.Contains(website.Evidence, evidence => evidence.Type == WebsiteEvidenceType.OpenGraphUrl);
        Assert.Contains(website.Evidence, evidence => evidence.Type == WebsiteEvidenceType.BaseUrl);
        Assert.Contains(website.Evidence, evidence => evidence.Type == WebsiteEvidenceType.InternalLink);
        Assert.False(website.IsProvisional);
    }

    [Fact]
    public void ExplicitWebsiteRootsOverrideAutomaticBoundariesAndOutputMappings()
    {
        using var fixture = new CollectionFixture();
        fixture.Write("bundle/site/index.html", "<html><body></body></html>");
        fixture.Write("bundle/example.org/index.html", "<html><body></body></html>");
        var configuration = CreateConfiguration();
        configuration.Websites.Add(new WebsiteConfiguration
        {
            Name = "configured-site",
            Match = new WebsiteMatchConfiguration
            {
                SourceDirectories = new List<string> { "bundle/site" },
                Hostnames = new List<string> { "site.example" }
            },
            Output = new WebsiteOutputConfiguration
            {
                DirectoryName = "site-output",
                Mode = "mirrored-per-site"
            }
        });

        var result = _service.Discover(fixture.Root, configuration);

        Assert.Equal(2, result.Websites.Count);
        var configured = Assert.Single(result.Websites.Where(site => site.ConfiguredWebsiteName == "configured-site"));
        Assert.Equal("bundle/site", configured.SourceDirectory);
        Assert.Equal("site-output", configured.OutputDirectoryName);
        Assert.Equal("mirrored-per-site", configured.OutputMode);
        Assert.Equal(1, configured.Confidence);
        Assert.Contains(configured.Evidence, evidence => evidence.Type == WebsiteEvidenceType.ExplicitSourceDirectory);
        Assert.Contains(configured.Evidence, evidence => evidence.Type == WebsiteEvidenceType.ExplicitHostname);
        Assert.Contains(result.Websites, site => site.SourceDirectory == "bundle/example.org");
    }

    [Fact]
    public void ReportsMultipleHostnameBoundariesAtOneSourceRootAsAmbiguous()
    {
        using var fixture = new CollectionFixture();
        fixture.Write("batch/page-a.html", """
            <link rel="canonical" href="https://alpha.example/page-a">
            """);
        fixture.Write("batch/page-b.html", """
            <link rel="canonical" href="https://beta.example/page-b">
            """);

        var result = _service.Discover(fixture.Root);

        Assert.Equal(2, result.Websites.Count);
        Assert.All(result.Websites, site =>
        {
            Assert.Equal("batch", site.SourceDirectory);
            Assert.True(site.IsAmbiguous);
            Assert.True(site.IsProvisional);
        });
        Assert.True(result.HasAmbiguities);
    }

    [Fact]
    public void ResolvesAutomaticOutputDirectoryNameCollisionsWithStableSuffixes()
    {
        using var fixture = new CollectionFixture();
        fixture.Write("first/church.org/index.html", "<html></html>");
        fixture.Write("second/church.org/index.html", "<html></html>");

        var firstRun = _service.Discover(fixture.Root);
        var secondRun = _service.Discover(fixture.Root);

        Assert.Equal(2, firstRun.Websites.Count);
        Assert.Equal(
            firstRun.Websites.Select(site => site.OutputDirectoryName),
            secondRun.Websites.Select(site => site.OutputDirectoryName));
        Assert.Equal(2, firstRun.Websites.Select(site => site.OutputDirectoryName)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(firstRun.Websites, site =>
            Assert.StartsWith("church.org-", site.OutputDirectoryName, StringComparison.Ordinal));
        Assert.Contains(firstRun.Diagnostics, diagnostic => diagnostic.Message.Contains("collision", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RejectsInvalidConfigurationBeforeReadingTheCollection()
    {
        using var fixture = new CollectionFixture();
        fixture.Write("church.org/index.html", "<html></html>");
        var configuration = CreateConfiguration();
        configuration.Websites.Add(new WebsiteConfiguration
        {
            Name = "first",
            Match = new WebsiteMatchConfiguration { SourceDirectories = new List<string> { "church.org" } },
            Output = new WebsiteOutputConfiguration { DirectoryName = "same-output" }
        });
        configuration.Websites.Add(new WebsiteConfiguration
        {
            Name = "second",
            Match = new WebsiteMatchConfiguration { SourceDirectories = new List<string> { "another" } },
            Output = new WebsiteOutputConfiguration { DirectoryName = "SAME-OUTPUT" }
        });

        var result = _service.Discover(fixture.Root, configuration);

        Assert.False(result.IsValid);
        Assert.Empty(result.Websites);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.IsError &&
            diagnostic.Message.Contains("collides", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void HostnameOnlyConfigurationAttachesToAUniqueDiscoveredBoundary()
    {
        using var fixture = new CollectionFixture();
        fixture.Write("downloads/www.example.org/index.html", "<html></html>");
        var configuration = CreateConfiguration();
        configuration.Websites.Add(new WebsiteConfiguration
        {
            Name = "example",
            Match = new WebsiteMatchConfiguration
            {
                Hostnames = new List<string> { "example.org" }
            },
            Output = new WebsiteOutputConfiguration { DirectoryName = "example-site" }
        });

        var result = _service.Discover(fixture.Root, configuration);
        var website = Assert.Single(result.Websites);

        Assert.Equal("example", website.ConfiguredWebsiteName);
        Assert.Equal("downloads/www.example.org", website.SourceDirectory);
        Assert.Equal("example-site", website.OutputDirectoryName);
        Assert.Contains("example.org", website.Hostnames);
    }

    private static ExtractorConfiguration CreateConfiguration() => new()
    {
        ConfigVersion = YamlConfigurationLoader.SupportedConfigVersion
    };

    private sealed class CollectionFixture : IDisposable
    {
        public string Root { get; } = Path.Combine(
            Path.GetTempPath(),
            $"WebsiteMarkdownExtractor.DiscoveryTests-{Guid.NewGuid():N}");

        public CollectionFixture() => Directory.CreateDirectory(Root);

        public void Write(string relativePath, string content)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }
}
