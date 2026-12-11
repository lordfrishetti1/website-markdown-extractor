using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class TemplateDiscoveryServiceTests
{
    private readonly TemplateDiscoveryService _templateDiscovery = new();

    [Fact]
    public async Task GroupsRecurringStructuresAndKeepsDifferentTemplatesSeparate()
    {
        using var fixture = new TemplateFixture();
        fixture.WriteSource("church.org/article-one.html", ArticlePage("A Story", "css-a1b2c3d4", "article story"));
        fixture.WriteSource("church.org/article-two.html", ArticlePage("Another Story", "css-b5c6d7e8", "story article"));
        fixture.WriteSource("church.org/list-one.html", ListingPage("Recent Pages", "listing"));
        fixture.WriteSource("church.org/list-two.html", ListingPage("Older Pages", "listing"));

        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var result = _templateDiscovery.Discover(inventory, pages);

        Assert.Equal(2, result.Templates.Count);
        Assert.All(result.Templates, template => Assert.Equal(2, template.PagePaths.Count));
        Assert.Empty(result.UnmatchedPagePaths);
        Assert.Contains(result.Templates, template =>
            template.PagePaths.Contains("church.org/article-one.html") &&
            template.PagePaths.Contains("church.org/article-two.html"));
        Assert.Contains(result.Templates, template =>
            template.PagePaths.Contains("church.org/list-one.html") &&
            template.PagePaths.Contains("church.org/list-two.html"));
        Assert.All(result.Templates, template =>
            Assert.Contains(template.Evidence, evidence => evidence.Category == "repeated-navigation"));
    }

    [Fact]
    public async Task ClassTokenOrderAndUnstableGeneratedTokensDoNotSplitTemplates()
    {
        using var fixture = new TemplateFixture();
        fixture.WriteSource("church.org/first.html", ArticlePage("First", "css-12a4bcde", "content narrative"));
        fixture.WriteSource("church.org/second.html", ArticlePage("Second", "css-98f7abcd", "narrative content"));

        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var result = _templateDiscovery.Discover(inventory, pages);
        var template = Assert.Single(result.Templates);

        Assert.Equal(2, template.PagePaths.Count);
        Assert.Contains(template.Evidence, evidence => evidence.Category == "unstable-token-discount");
        Assert.All(result.PageSummaries, summary =>
            Assert.Contains(summary.UnstableTokens, token => token.StartsWith("css-", StringComparison.Ordinal)));
        Assert.Equal(
            result.PageSummaries[0].StableClassTokens,
            result.PageSummaries[1].StableClassTokens);
    }

    [Fact]
    public async Task TemplateIdentifiersAreDeterministicRegardlessOfLoadedPageOrder()
    {
        using var fixture = new TemplateFixture();
        fixture.WriteSource("church.org/one.html", ArticlePage("One", "css-a1b2c3d4", "article story"));
        fixture.WriteSource("church.org/two.html", ArticlePage("Two", "css-b5c6d7e8", "story article"));
        fixture.WriteSource("church.org/three.html", ArticlePage("Three", "css-c9d8e7f6", "story article"));

        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var first = _templateDiscovery.Discover(inventory, pages);
        var reversed = _templateDiscovery.Discover(inventory, pages.Reverse().ToArray());

        Assert.Equal(
            first.Templates.Select(template => template.TemplateId),
            reversed.Templates.Select(template => template.TemplateId));
        Assert.Equal(first.Templates[0].PagePaths, reversed.Templates[0].PagePaths);
    }

    [Fact]
    public async Task VisibleTextLengthExcludesScriptsAndExplicitlyHiddenContent()
    {
        using var fixture = new TemplateFixture();
        fixture.WriteSource("church.org/visible.html", ArticlePage("Visible", "css-a1b2c3d4", "article story"));
        fixture.WriteSource(
            "church.org/hidden.html",
            ArticlePage("Visible", "css-b5c6d7e8", "story article")
                .Replace(
                    "</body>",
                    "<script>script-only-text-that-must-not-be-counted</script>" +
                    "<style>.hidden{display:none}</style>" +
                    "<div hidden>hidden-attribute-text-that-must-not-be-counted</div>" +
                    "<div aria-hidden=\"true\">aria-hidden-text-that-must-not-be-counted</div>" +
                    "<span style=\"display: none\">inline-hidden-text-that-must-not-be-counted</span>" +
                    "</body>",
                    StringComparison.Ordinal));

        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var result = _templateDiscovery.Discover(inventory, pages);

        Assert.Equal(
            result.PageSummaries[0].VisibleTextLength,
            result.PageSummaries[1].VisibleTextLength);
    }

    [Fact]
    public async Task IdenticalStructuresOnDifferentWebsitesReceiveSeparateSiteScopedIds()
    {
        using var fixture = new TemplateFixture();
        fixture.WriteSource("church.org/one.html", ArticlePage("One", "css-a1b2c3d4", "article story"));
        fixture.WriteSource("church.org/two.html", ArticlePage("Two", "css-b5c6d7e8", "story article"));
        fixture.WriteSource("example.net/one.html", ArticlePage("One", "css-a1b2c3d4", "article story"));
        fixture.WriteSource("example.net/two.html", ArticlePage("Two", "css-b5c6d7e8", "story article"));

        var church = await fixture.DiscoverSiteAsync("church.org", _templateDiscovery);
        var example = await fixture.DiscoverSiteAsync("example.net", _templateDiscovery);

        var churchTemplate = Assert.Single(church.Templates);
        var exampleTemplate = Assert.Single(example.Templates);
        Assert.NotEqual(churchTemplate.TemplateId, exampleTemplate.TemplateId);
        Assert.All(churchTemplate.PagePaths, path => Assert.StartsWith("church.org/", path, StringComparison.Ordinal));
        Assert.All(exampleTemplate.PagePaths, path => Assert.StartsWith("example.net/", path, StringComparison.Ordinal));
    }

    private static string ArticlePage(string title, string generatedClass, string articleClasses) => $$"""
        <!doctype html>
        <html><body>
          <header class="site-header"><nav class="primary-nav"><a href="/">Home</a><a href="/about">About</a></nav></header>
          <main role="main"><article id="story" class="{{articleClasses}} {{generatedClass}}">
            <h1>{{title}}</h1>
            <p>This is a sample article paragraph with enough visible text to represent document content.</p>
            <p>Another paragraph appears in every article template fixture.</p>
          </article></main>
          <footer class="site-footer"><a href="/contact">Contact</a></footer>
        </body></html>
        """;

    private static string ListingPage(string title, string listClass) => $$"""
        <!doctype html>
        <html><body>
          <header class="site-header"><nav class="primary-nav"><a href="/">Home</a><a href="/about">About</a></nav></header>
          <main role="main"><section class="{{listClass}}">
            <h1>{{title}}</h1>
            <ul><li><a href="/first">First destination</a></li><li><a href="/second">Second destination</a></li></ul>
          </section></main>
          <footer class="site-footer"><a href="/contact">Contact</a></footer>
        </body></html>
        """;

    private sealed class TemplateFixture : IDisposable
    {
        public string Root { get; } = Path.Combine(
            Path.GetTempPath(),
            $"WebsiteMarkdownExtractor.TemplateDiscoveryTests-{Guid.NewGuid():N}");

        public string SourceRoot { get; }
        public string OutputRoot { get; }

        public TemplateFixture()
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

        public async Task<WebsiteTemplateDiscoveryResult> DiscoverSiteAsync(
            string sourceDirectory,
            TemplateDiscoveryService templateDiscovery)
        {
            var (inventory, pages) = await LoadSiteAsync(sourceDirectory);
            return templateDiscovery.Discover(inventory, pages);
        }

        public async Task<(WebsiteHtmlFileInventory Inventory, IReadOnlyList<HtmlDocumentLoadResult> Pages)> LoadSiteAsync(
            string sourceDirectory)
        {
            var collection = new WebsiteDiscoveryService().Discover(SourceRoot);
            var pathSafety = new PathSafetyValidator(SourceRoot, OutputRoot);
            var fileDiscovery = new HtmlFileDiscoveryService().Discover(collection, pathSafety);
            var inventory = Assert.Single(fileDiscovery.Websites.Where(site =>
                site.Website.SourceDirectory == sourceDirectory));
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
