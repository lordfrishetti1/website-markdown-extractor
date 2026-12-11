using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class DiscoveredProfileRecommendationWriterTests
{
    [Fact]
    public async Task SerializerProducesStableRecommendationOnlyYaml()
    {
        using var fixture = new RecommendationFixture();
        fixture.WriteSource("church.org/one.html", ArticlePage("One", "article story"));
        fixture.WriteSource("church.org/two.html", ArticlePage("Two", "story article"));
        var (inventory, pages) = await fixture.LoadSiteAsync();
        var discovery = new TemplateDiscoveryService().Discover(inventory, pages);
        var reversedDiscovery = new TemplateDiscoveryService().Discover(inventory, pages.Reverse().ToArray());
        var serializer = new DiscoveredProfileRecommendationSerializer();

        var yaml = serializer.Serialize(discovery);

        Assert.Equal(yaml, serializer.Serialize(discovery));
        Assert.Equal(yaml, serializer.Serialize(reversedDiscovery));
        Assert.Contains("kind: discovered-profile-recommendations", yaml);
        Assert.Contains("recommendationVersion: 1", yaml);
        Assert.Contains("trust: recommendation-only", yaml);
        Assert.Contains("candidateContentSelectors:", yaml);
        Assert.Contains("candidateTitleSelectors:", yaml);
        Assert.Contains("recurringExclusions:", yaml);
        Assert.Contains("confidence:", yaml);
        Assert.Contains("representativeSourcePaths:", yaml);
        Assert.Contains("warnings:", yaml);
        Assert.DoesNotContain("configVersion:", yaml);
    }

    [Fact]
    public async Task WriterUsesOnlyWebsiteMetadataPathAndDoesNotMutateSourceOrUserConfig()
    {
        using var fixture = new RecommendationFixture();
        fixture.WriteSource("church.org/one.html", ArticlePage("One", "article story"));
        fixture.WriteSource("church.org/two.html", ArticlePage("Two", "story article"));
        var configPath = Path.Combine(fixture.Root, "extractor.yaml");
        const string userConfiguration = "configVersion: 1\ncollectionSettings:\n  name: user-owned\n";
        File.WriteAllText(configPath, userConfiguration);
        var sourcePath = Path.Combine(fixture.SourceRoot, "church.org", "one.html");
        var sourceBefore = File.ReadAllBytes(sourcePath);
        var (inventory, pages) = await fixture.LoadSiteAsync();
        var discovery = new TemplateDiscoveryService().Discover(inventory, pages);
        var pathSafety = new PathSafetyValidator(fixture.SourceRoot, fixture.OutputRoot);
        var writer = new DiscoveredProfileRecommendationWriter();

        var result = writer.Write(pathSafety, discovery);

        var expectedPath = Path.Combine(
            fixture.OutputRoot,
            inventory.Website.OutputDirectoryName,
            ".extractor",
            "discovered-profiles.yaml");
        Assert.True(result.WasWritten);
        Assert.Equal(expectedPath, result.OutputPath);
        Assert.True(File.Exists(expectedPath));
        Assert.Equal(userConfiguration, File.ReadAllText(configPath));
        Assert.Equal(sourceBefore, File.ReadAllBytes(sourcePath));

        var yaml = File.ReadAllText(expectedPath);
        Assert.Contains("trust: recommendation-only", yaml);
        Assert.Throws<ConfigurationLoadException>(() =>
            new YamlConfigurationLoader().LoadFromText(yaml, "discovered-profiles.yaml"));
    }

    [Fact]
    public async Task WriterDoesNotCreateMetadataOutputWithoutRecurringTemplates()
    {
        using var fixture = new RecommendationFixture();
        fixture.WriteSource("church.org/only.html", ArticlePage("Only", "article story"));
        var (inventory, pages) = await fixture.LoadSiteAsync();
        var discovery = new TemplateDiscoveryService().Discover(inventory, pages);
        var writer = new DiscoveredProfileRecommendationWriter();
        var pathSafety = new PathSafetyValidator(fixture.SourceRoot, fixture.OutputRoot);

        var result = writer.Write(pathSafety, discovery);

        Assert.False(result.WasWritten);
        Assert.Null(result.OutputPath);
        Assert.NotNull(result.Message);
        Assert.False(Directory.Exists(Path.Combine(
            fixture.OutputRoot,
            inventory.Website.OutputDirectoryName,
            ".extractor")));
    }

    private static string ArticlePage(string title, string classes) => $$"""
        <!doctype html>
        <html>
          <head><title>{{title}}</title><meta property="og:title" content="{{title}}"></head>
          <body>
            <header><nav><a href="/">Home</a><a href="/about">About</a></nav></header>
            <main role="main"><article class="{{classes}}">
              <h1>{{title}}</h1>
              <p>This synthetic article contains enough ordinary text to provide a repeatable structure.</p>
            </article></main>
            <footer><a href="/contact">Contact</a></footer>
          </body>
        </html>
        """;

    private sealed class RecommendationFixture : IDisposable
    {
        public string Root { get; } = Path.Combine(
            Path.GetTempPath(),
            $"WebsiteMarkdownExtractor.RecommendationTests-{Guid.NewGuid():N}");

        public string SourceRoot { get; }
        public string OutputRoot { get; }

        public RecommendationFixture()
        {
            SourceRoot = Directory.CreateDirectory(Path.Combine(Root, "source")).FullName;
            OutputRoot = Directory.CreateDirectory(Path.Combine(Root, "output")).FullName;
        }

        public void WriteSource(string relativePath, string content)
        {
            var path = Path.Combine(SourceRoot, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        public async Task<(WebsiteHtmlFileInventory Inventory, IReadOnlyList<HtmlDocumentLoadResult> Pages)> LoadSiteAsync()
        {
            var collection = new WebsiteDiscoveryService().Discover(SourceRoot);
            var pathSafety = new PathSafetyValidator(SourceRoot, OutputRoot);
            var fileDiscovery = new HtmlFileDiscoveryService().Discover(collection, pathSafety);
            var inventory = Assert.Single(fileDiscovery.Websites);
            var loader = new HtmlDocumentLoader();
            var pages = new List<HtmlDocumentLoadResult>();
            foreach (var file in inventory.HtmlFiles)
            {
                pages.Add(await loader.LoadAsync(file, inventory.Website));
            }

            return (inventory, pages);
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
