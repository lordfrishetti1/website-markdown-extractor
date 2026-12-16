using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Review;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class PageTitleDetectionServiceTests
{
    private static readonly string LongProse = string.Join(
        " ",
        Enumerable.Repeat(
            "The historical document preserves its original context, evidence, and careful detail for readers.",
            8));

    private readonly PageTitleDetectionService _detector = new();

    [Fact]
    public async Task ExactConfiguredPageTitleOverridesAllDocumentSources()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/articles/special.html", ContentPage(
            "<title>HTML title</title><meta property='og:title' content='Open Graph title'>",
            "<h1>Document heading</h1><p class='configured-title'>Selector title</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var configuration = ResolveConfiguration(inventory, page, new ExtractorConfiguration
        {
            Websites =
            {
                new WebsiteConfiguration
                {
                    Name = inventory.Website.Name,
                    Match = new WebsiteMatchConfiguration
                    {
                        SourceDirectories = new List<string> { inventory.Website.SourceDirectory }
                    },
                    Overrides =
                    {
                        new PageOverrideConfiguration
                        {
                            Match = new PageMatchConfiguration { Path = page.SourceRelativePath },
                            PageTitle = "Exact configured title: Original Case!"
                        }
                    }
                }
            }
        });

        var result = Detect(templates, pages, page, configuration);

        Assert.Equal("Exact configured title: Original Case!", result.Title);
        Assert.Equal(PageTitleSource.ConfiguredPageRule, result.Source);
        Assert.Equal(result.Title, result.FilenameTitle);
    }

    [Fact]
    public async Task UsesConfiguredTitleSelectorsInOrderBeforeH1()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/page.html", ContentPage(
            "<title>HTML title</title>",
            "<h1>Document heading</h1><p class='first-title'>First selector</p><p class='second-title'>Second selector</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var configuration = ResolveConfiguration(inventory, page, ProfileConfiguration(
            new ExtractionProfile
            {
                TitleSelectors = new List<string> { ".first-title", ".second-title" }
            }));

        var result = Detect(templates, pages, page, configuration);

        Assert.Equal("First selector", result.Title);
        Assert.Equal(PageTitleSource.ConfiguredSelector, result.Source);
        Assert.Equal(".first-title", result.MatchedSelector);
    }

    [Fact]
    public async Task PrefersPrimaryDocumentH1ToMetadataAndHtmlTitle()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/page.html", ContentPage(
            "<title>HTML title</title><meta name='title' content='Metadata title'>",
            "<h1>Primary document H1</h1>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);

        var result = Detect(templates, pages, page);

        Assert.Equal("Primary document H1", result.Title);
        Assert.Equal(PageTitleSource.PrimaryDocumentH1, result.Source);
    }

    [Fact]
    public async Task PrefersReliableMetadataBeforeOpenGraphAndStructuredData()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/page.html", ContentPage(
            """
            <title>HTML title</title>
            <meta name="citation_title" content="Reliable metadata title">
            <meta property="og:title" content="Open Graph title">
            <script type="application/ld+json">{"@type":"Article","headline":"Structured title"}</script>
            """,
            "<p>Body without a heading.</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);

        var result = Detect(templates, pages, page);

        Assert.Equal("Reliable metadata title", result.Title);
        Assert.Equal(PageTitleSource.Metadata, result.Source);
    }

    [Fact]
    public async Task PrefersOpenGraphBeforeStructuredData()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/page.html", ContentPage(
            """
            <title>HTML title</title>
            <meta property="og:title" content="Open Graph title">
            <script type="application/ld+json">{"@type":"Article","headline":"Structured title"}</script>
            """,
            "<p>Body without a heading.</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);

        var result = Detect(templates, pages, page);

        Assert.Equal("Open Graph title", result.Title);
        Assert.Equal(PageTitleSource.OpenGraph, result.Source);
    }

    [Fact]
    public async Task UsesStructuredDataBeforeHtmlTitle()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/page.html", ContentPage(
            """
            <title>HTML title</title>
            <script type="application/ld+json">
              {"@context":"https://schema.org","@type":"Article","headline":"Structured article title"}
            </script>
            """,
            "<p>Body without a heading.</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);

        var result = Detect(templates, pages, page);

        Assert.Equal("Structured article title", result.Title);
        Assert.Equal(PageTitleSource.StructuredData, result.Source);
    }

    [Fact]
    public async Task UsesHtmlTitleWhenNoHigherPrioritySourceExists()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/page.html", ContentPage(
            "<title>Original Archive: A Historical Account</title>",
            "<p>Body without a heading.</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);

        var result = Detect(templates, pages, page);

        Assert.Equal("Original Archive: A Historical Account", result.Title);
        Assert.Equal(PageTitleSource.HtmlTitle, result.Source);
    }

    [Fact]
    public async Task UsesStyledArticleHeaderAndSeparatesItFromTheMarkdownBody()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/articles/body.html", """
            <!doctype html>
            <html><head><title>Church Archive - Articles</title></head>
            <body><main><article>
              <div style="font-size:24px;font-weight:bold">A Member of The Body</div>
              <div style="font-size:14px">
                Tuesday, October 13, 2009 at 9:59AM<br>
                Jeff Smith in Church Life
              </div>
              <div><p>The article body preserves its exact wording and meaningful details. It explains the historical subject with care, retaining every original phrase and the complete discussion for archive readers.</p></div>
            </article></main></body></html>
            """);
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var pipeline = new PageExtractionPipeline();
        var analysis = pipeline.Analyze(
            page,
            inventory,
            pages,
            templates,
            new ExtractorConfiguration());
        var sourcePath = Path.Combine(fixture.SourceRoot, "church.org", "articles", "body.html");
        var sourceBytes = File.ReadAllBytes(sourcePath);
        var converted = pipeline.Convert(
            page,
            analysis,
            fixture.SourceRoot,
            preserveImages: false,
            missingImageAction: "keep");
        var preview = new ReviewPreviewService().GenerateFromExtractionContext(
            page,
            inventory,
            pages,
            templates,
            new ExtractorConfiguration(),
            fixture.SourceRoot);

        Assert.Equal("A Member of The Body", analysis.Title.Title);
        Assert.Equal(PageTitleSource.ArticleHeader, analysis.Title.Source);
        Assert.Contains("The article body preserves its exact wording and meaningful details.", converted.Markdown);
        Assert.DoesNotContain("A Member of The Body", converted.Markdown);
        Assert.DoesNotContain("Jeff Smith", converted.Markdown);
        Assert.DoesNotContain("October 13, 2009", converted.Markdown);
        Assert.Contains(converted.LossLedger, item =>
            item.StartsWith("article-header-separated:title:", StringComparison.Ordinal));
        Assert.Contains(converted.LossLedger, item =>
            item.StartsWith("article-header-separated:metadata:", StringComparison.Ordinal));
        Assert.Contains("The article body preserves its exact wording and meaningful details.", converted.SelectedContentHtml);
        Assert.Equal("A Member of The Body", preview.Title);
        Assert.Equal("Jeff Smith", preview.Author);
        Assert.Equal("Tuesday, October 13, 2009 at 9:59AM", preview.PublicationDate);
        Assert.Equal("Tuesday, October 13, 2009 at 9:59AM", preview.OriginalDateText);
        Assert.Equal("Church Life", preview.Category);
        Assert.Contains(preview.MetadataEvidence, item => item.Contains("article-header-category", StringComparison.Ordinal));
        Assert.DoesNotContain("Jeff Smith", preview.Markdown);
        Assert.Equal(sourceBytes, File.ReadAllBytes(sourcePath));
    }

    [Fact]
    public async Task RetainsVisibleHeaderMetadataWhenItConflictsWithStructuredPublicationDate()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/articles/conflict.html", """
            <!doctype html>
            <html><head>
              <title>Church Archive - Articles</title>
              <meta property="article:published_time" content="2010-01-01">
              <meta property="article:modified_time" content="2010-02-01">
            </head><body><main><article>
              <div style="font-size:24px;font-weight:bold">A Member of The Body</div>
              <div style="font-size:14px">
                Tuesday, October 13, 2009 at 9:59AM<br>
                Jeff Smith in Church Life
              </div>
              <p>The historical article body remains intact for archive readers and preserves every meaningful original sentence.</p>
            </article></main></body></html>
            """);
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var pipeline = new PageExtractionPipeline();
        var analysis = pipeline.Analyze(
            page,
            inventory,
            pages,
            templates,
            new ExtractorConfiguration());
        var converted = pipeline.Convert(
            page,
            analysis,
            fixture.SourceRoot,
            preserveImages: false,
            missingImageAction: "keep");

        Assert.False(analysis.Metadata.CanSeparateHeaderMetadata);
        Assert.True(analysis.Metadata.RequiresReview);
        Assert.Equal("2010-01-01", analysis.Metadata.PublicationDate);
        Assert.Equal("2010-02-01", analysis.Metadata.ModificationDate);
        Assert.Contains("Tuesday, October 13, 2009 at 9:59AM", converted.Markdown);
        Assert.Contains("Jeff Smith in Church Life", converted.Markdown);
        Assert.DoesNotContain(converted.LossLedger, item =>
            item.StartsWith("article-header-separated:metadata:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("church.org/history/restoration/index.html", "restoration")]
    [InlineData("church.org/index.htm", "church.org")]
    public async Task UsesContainingDirectoryForIndexPageOnlyAsFallback(string relativePath, string expectedTitle)
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource(relativePath, ContentPage("<title></title>", "<p>Body without a heading.</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);

        var result = Detect(templates, pages, page);

        Assert.Equal(expectedTitle, result.Title);
        Assert.Equal(PageTitleSource.DirectoryName, result.Source);
        Assert.NotEqual("index", result.FilenameTitle);
    }

    [Fact]
    public async Task UsesSourceFilenameWhenNoTitleOrIndexDirectoryIsAvailable()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/articles/forgotten-account.html", ContentPage(
            "<title></title>",
            "<p>Body without a heading.</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);

        var result = Detect(templates, pages, page);

        Assert.Equal("forgotten-account", result.Title);
        Assert.Equal(PageTitleSource.SourceFileName, result.Source);
    }

    [Theory]
    [InlineData("The Restoration Movement | Historical Archive", "The Restoration Movement", TitleBrandingPosition.Suffix)]
    [InlineData("Historical Archive - The Restoration Movement", "The Restoration Movement", TitleBrandingPosition.Prefix)]
    public async Task ConfiguredBrandingIsRemovedOnlyFromFilenameTitle(
        string htmlTitle,
        string expectedFilenameTitle,
        TitleBrandingPosition expectedPosition)
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/page.html", ContentPage($"<title>{htmlTitle}</title>", "<p>Body without a heading.</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = Assert.Single(pages);
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var configuration = ResolveConfiguration(
            inventory,
            page,
            ProfileConfiguration(new ExtractionProfile { BrandingPattern = "Historical Archive" }));

        var result = Detect(templates, pages, page, configuration);

        Assert.Equal(htmlTitle, result.Title);
        Assert.Equal(expectedFilenameTitle, result.FilenameTitle);
        Assert.Equal(expectedPosition, result.Branding?.Position);
        Assert.Equal(TitleBrandingEvidenceSource.Configuration, result.Branding?.Source);
    }

    [Fact]
    public async Task InfersConsistentBrandingOnlyFromPagesWithinTheSameWebsite()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/one.html", ContentPage(
            "<title>First Historical Text | Church Archive</title>",
            "<p>Body without a heading.</p>"));
        fixture.WriteSource("church.org/two.html", ContentPage(
            "<title>Second Historical Text | Church Archive</title>",
            "<p>Body without a heading.</p>"));
        fixture.WriteSource("church.org/three.html", ContentPage(
            "<title>Third Historical Text | Church Archive</title>",
            "<p>Body without a heading.</p>"));
        fixture.WriteSource("example.net/one.html", ContentPage(
            "<title>Another First Text | Church Archive</title>",
            "<p>Body without a heading.</p>"));
        fixture.WriteSource("example.net/two.html", ContentPage(
            "<title>Another Second Text | Church Archive</title>",
            "<p>Body without a heading.</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var (_, otherPages) = await fixture.LoadSiteAsync("example.net");
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);

        var result = Detect(templates, pages.Concat(otherPages).ToArray(), page);

        Assert.Equal("First Historical Text | Church Archive", result.Title);
        Assert.Equal("First Historical Text", result.FilenameTitle);
        Assert.Equal("Church Archive", result.Branding?.BrandText);
        Assert.Equal(TitleBrandingEvidenceSource.CrossPageConsistency, result.Branding?.Source);
        Assert.Equal(3, result.Branding?.SupportingPageCount);
        Assert.Contains(result.Diagnostics, message =>
            message.Contains("outside this website", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PreservesBrandingSeparatorWhenCrossPageEvidenceDoesNotSupportRemoval()
    {
        using var fixture = new TitleFixture();
        fixture.WriteSource("church.org/one.html", ContentPage(
            "<title>First Work | Historical Archive</title>",
            "<p>Body without a heading.</p>"));
        fixture.WriteSource("church.org/two.html", ContentPage(
            "<title>Second Work - Another Title</title>",
            "<p>Body without a heading.</p>"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);

        var result = Detect(templates, pages, page);

        Assert.Equal("First Work | Historical Archive", result.Title);
        Assert.Equal(result.Title, result.FilenameTitle);
        Assert.Null(result.Branding);
    }

    private static PageTitleDetectionResult Detect(
        WebsiteTemplateDiscoveryResult templates,
        IReadOnlyList<HtmlDocumentLoadResult> pages,
        HtmlDocumentLoadResult page,
        PageConfigurationResolution? configuration = null)
    {
        var extractorConfiguration = new ExtractorConfiguration();
        var contentConfiguration = new PageConfigurationResolver().Resolve(
            extractorConfiguration,
            new PageMatchContext
            {
                WebsiteName = templates.Website.Name,
                SourceDirectory = templates.Website.SourceDirectory,
                RelativeSourcePath = page.SourceRelativePath,
                Document = page.Document
            });
        var discoveredTemplate = templates.Templates.FirstOrDefault(template =>
            template.PagePaths.Contains(page.SourceRelativePath, StringComparer.OrdinalIgnoreCase));
        var selection = new ContentCandidateScoringService().Select(
            page.Document!,
            contentConfiguration,
            discoveredTemplate);
        var classification = new ErrorPageClassifier().Classify(
            page.SourceRelativePath,
            page.Document,
            extractorConfiguration,
            selection,
            page.Diagnostics);
        return new PageTitleDetectionService().Detect(
            templates,
            pages,
            page,
            classification,
            selection,
            configuration);
    }

    private static PageConfigurationResolution ResolveConfiguration(
        WebsiteHtmlFileInventory inventory,
        HtmlDocumentLoadResult page,
        ExtractorConfiguration configuration) =>
        new PageConfigurationResolver().Resolve(configuration, new PageMatchContext
        {
            WebsiteName = inventory.Website.Name,
            SourceDirectory = inventory.Website.SourceDirectory,
            RelativeSourcePath = page.SourceRelativePath,
            Document = page.Document
        });

    private static ExtractorConfiguration ProfileConfiguration(ExtractionProfile profile)
    {
        var configuration = new ExtractorConfiguration();
        configuration.Profiles["site"] = profile;
        configuration.Websites.Add(new WebsiteConfiguration
        {
            Name = "church.org",
            Match = new WebsiteMatchConfiguration { SourceDirectories = new List<string> { "church.org" } },
            Profile = "site"
        });
        return configuration;
    }

    private static string ContentPage(string head, string content) => $$"""
        <!doctype html>
        <html>
          <head>{{head}}</head>
          <body><main><article>{{content}}<p>{{LongProse}}</p></article></main></body>
        </html>
        """;

    private sealed class TitleFixture : IDisposable
    {
        private readonly string _root = Path.Combine(
            Path.GetTempPath(),
            $"WebsiteMarkdownExtractor.TitleTests-{Guid.NewGuid():N}");

        public string SourceRoot { get; }
        private string OutputRoot { get; }

        public TitleFixture()
        {
            SourceRoot = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
            OutputRoot = Directory.CreateDirectory(Path.Combine(_root, "output")).FullName;
        }

        public void WriteSource(string relativePath, string content)
        {
            var path = Path.Combine(SourceRoot, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        public async Task<(WebsiteHtmlFileInventory Inventory, IReadOnlyList<HtmlDocumentLoadResult> Pages)> LoadSiteAsync(
            string siteName)
        {
            var discoveryConfiguration = new ExtractorConfiguration
            {
                ConfigVersion = 1,
                Websites =
                {
                    new WebsiteConfiguration
                    {
                        Name = siteName,
                        Match = new WebsiteMatchConfiguration
                        {
                            SourceDirectories = new List<string> { siteName }
                        },
                        Output = new WebsiteOutputConfiguration { DirectoryName = siteName }
                    }
                }
            };
            var collection = new WebsiteDiscoveryService().Discover(SourceRoot, discoveryConfiguration);
            var safety = new PathSafetyValidator(SourceRoot, OutputRoot);
            var result = new HtmlFileDiscoveryService().Discover(collection, safety);
            var inventory = Assert.Single(result.Websites.Where(site =>
                site.Website.Name.Equals(siteName, StringComparison.OrdinalIgnoreCase)));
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
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
    }
}
