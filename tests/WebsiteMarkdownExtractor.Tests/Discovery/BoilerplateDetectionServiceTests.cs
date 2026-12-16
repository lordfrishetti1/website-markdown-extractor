using AngleSharp.Dom;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class BoilerplateDetectionServiceTests
{
    private static readonly string LongProse = string.Join(
        " ",
        Enumerable.Repeat(
            "The historical document explains its subject with context, evidence, and careful detail.",
            8));

    private readonly BoilerplateDetectionService _detector = new();

    [Fact]
    public async Task ExcludesRecurringNavigationAndFooterButPreservesRepeatedArticleText()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", ArticlePage("First", LongProse, includeSidebar: true));
        fixture.WriteSource("church.org/two.html", ArticlePage("Second", LongProse, includeSidebar: true));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var selection = SelectContent(page.Document!);

        var result = _detector.Detect(
            templates,
            pages,
            page,
            Classify(page, selection),
            selection);

        Assert.Equal(2, result.PeerPageCount);
        Assert.Contains(result.ExcludedElements, element => element.ClassList.Contains("site-header"));
        Assert.Contains(result.ExcludedElements, element => element.ClassList.Contains("site-footer"));
        Assert.Contains(result.ExcludedElements, element => element.ClassList.Contains("site-sidebar"));
        var repeatedArticleParagraph = Assert.Single(result.Decisions.Where(decision =>
            decision.Element.TagName.Equals("P", StringComparison.OrdinalIgnoreCase) &&
            decision.Element.TextContent.Trim() == LongProse));
        Assert.Equal(BoilerplateDisposition.Preserve, repeatedArticleParagraph.Disposition);
        Assert.True(repeatedArticleParagraph.RepeatedWithinTemplate);
        Assert.Contains(repeatedArticleParagraph.Evidence, item => item.Signal == "repeated-template-text");
    }

    [Theory]
    [InlineData("multi-table")]
    [InlineData("single-cell-table")]
    [InlineData("body-direct")]
    [InlineData("nested-content")]
    public async Task PreservesLegacyLayoutsAndMeaningfulContentRegardlessOfMarkup(string layout)
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", LegacyPage(layout, "First"));
        fixture.WriteSource("church.org/two.html", LegacyPage(layout, "Second"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var selection = layout == "nested-content" ? SelectContent(page.Document!) : null;

        var result = _detector.Detect(
            templates,
            pages,
            page,
            Classify(page, selection),
            selection);

        Assert.DoesNotContain(result.Decisions, decision =>
            decision.Disposition == BoilerplateDisposition.Exclude &&
            (decision.Element.TagName.Equals("TABLE", StringComparison.OrdinalIgnoreCase) ||
             decision.Element.TagName.Equals("TD", StringComparison.OrdinalIgnoreCase) ||
             decision.Element.TagName.Equals("BODY", StringComparison.OrdinalIgnoreCase) ||
             decision.Element.ClassList.Contains("article-content")));

        if (layout is "multi-table" or "single-cell-table")
        {
            Assert.Contains(result.Decisions, decision =>
                decision.Element.TagName.Equals("TABLE", StringComparison.OrdinalIgnoreCase) &&
                decision.Disposition == BoilerplateDisposition.Preserve);
            Assert.Contains(result.Decisions, decision =>
                decision.Element.TagName.Equals("TD", StringComparison.OrdinalIgnoreCase) &&
                decision.Disposition == BoilerplateDisposition.Preserve);
        }
        else if (layout == "body-direct")
        {
            Assert.Contains(result.Decisions, decision =>
                decision.Element.TagName.Equals("BODY", StringComparison.OrdinalIgnoreCase) &&
                decision.Disposition == BoilerplateDisposition.Preserve);
        }
        else
        {
            Assert.Contains(result.Decisions, decision =>
                decision.Element.ClassList.Contains("article-content") &&
                decision.Disposition == BoilerplateDisposition.Preserve);
            Assert.Contains(result.Decisions, decision =>
                decision.Element.TagName.Equals("SECTION", StringComparison.OrdinalIgnoreCase) &&
                decision.Disposition == BoilerplateDisposition.Preserve);
        }
    }

    [Fact]
    public async Task ExplicitResolvedExcludeSelectorsAreReturnedAsHighConfidenceRecommendations()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", ArticlePage("First", LongProse, includeCustomBlock: true));
        fixture.WriteSource("church.org/two.html", ArticlePage("Second", LongProse, includeCustomBlock: true));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var selection = SelectContent(page.Document!);
        var configuration = ResolveExcludeConfiguration(inventory, page, ".custom-exclude");
        Assert.False(configuration.NeedsReview);
        Assert.Contains(".custom-exclude", configuration.Profile.ExcludeSelectors.Value);

        var result = _detector.Detect(
            templates,
            pages,
            page,
            Classify(page, selection),
            selection,
            configuration);

        var excluded = Assert.Single(result.Decisions.Where(decision =>
            decision.Element.ClassList.Contains("custom-exclude")));
        Assert.Equal(BoilerplateDisposition.Exclude, excluded.Disposition);
        Assert.Equal(BoilerplateConfidenceCategory.High, excluded.Confidence);
        Assert.Contains(excluded.Evidence, item => item.Signal == "configured-exclude-selector");
    }

    [Fact]
    public async Task RecurrenceCountsOnlyPagesInTheTargetTemplate()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/article-one.html", TemplateArticlePage("First"));
        fixture.WriteSource("church.org/article-two.html", TemplateArticlePage("Second"));
        fixture.WriteSource("church.org/list-one.html", TemplateListingPage("Recent"));
        fixture.WriteSource("church.org/list-two.html", TemplateListingPage("Older"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        Assert.Equal(2, templates.Templates.Count);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("article-one.html", StringComparison.Ordinal));
        var targetTemplate = Assert.Single(templates.Templates.Where(template =>
            template.PagePaths.Contains(page.SourceRelativePath)));
        Assert.Equal(2, targetTemplate.PagePaths.Count);
        Assert.All(targetTemplate.PagePaths, path => Assert.Contains(pages, loadedPage =>
            loadedPage.SourceRelativePath == path && IsUsable(loadedPage)));
        var selection = SelectContent(page.Document!);

        var result = _detector.Detect(
            templates,
            pages,
            page,
            Classify(page, selection),
            selection);

        Assert.Equal(2, result.PeerPageCount);
        Assert.Equal(2, targetTemplate.PagePaths.Count);
        Assert.Contains(result.Decisions, decision =>
            decision.Element.ClassList.Contains("site-footer") &&
            decision.Evidence.Any(item =>
                item.Signal == "repeated-template-structure" &&
                item.Description.Contains("2 of 2 pages", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task IgnoresLoadedPagesOutsideTheDiscoveredWebsite()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", ArticlePage("First", LongProse));
        fixture.WriteSource("church.org/two.html", ArticlePage("Second", LongProse));
        fixture.WriteSource("example.net/one.html", ArticlePage("Other first", LongProse));
        fixture.WriteSource("example.net/two.html", ArticlePage("Other second", LongProse));
        var (churchInventory, churchPages) = await fixture.LoadSiteAsync("church.org");
        var (_, otherPages) = await fixture.LoadSiteAsync("example.net");
        var templates = new TemplateDiscoveryService().Discover(churchInventory, churchPages);
        var page = churchPages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var selection = SelectContent(page.Document!);

        var result = _detector.Detect(
            templates,
            churchPages.Concat(otherPages).ToArray(),
            page,
            Classify(page, selection),
            selection);

        Assert.Equal(2, result.PeerPageCount);
        Assert.Contains(result.Diagnostics, message =>
            message.Contains("outside this website", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PriorLowConfidenceClassificationWithholdsAutomaticExclusions()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", ArticlePage("First", LongProse));
        fixture.WriteSource("church.org/two.html", ArticlePage("Second", LongProse));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var selection = SelectContent(page.Document!);
        var uncertainClassification = new ErrorPageClassifier().Classify(
            page.SourceRelativePath,
            page.Document,
            new ExtractorConfiguration(),
            selection,
            new[]
            {
                new HtmlDecodingDiagnostic("Synthetic decoding warning.", IsError: false, RequiresReview: true)
            });

        var result = _detector.Detect(
            templates,
            pages,
            page,
            uncertainClassification,
            selection);

        Assert.Empty(result.ExcludedElements);
        Assert.True(result.RequiresReview);
        Assert.Contains(result.Decisions, decision =>
            decision.Element.ClassList.Contains("site-header") &&
            decision.Disposition == BoilerplateDisposition.NeedsReview);
    }

    [Fact]
    public async Task RemovesRepeatedTableNavigationButPreservesArticleTableText()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", TableLayoutPage("First"));
        fixture.WriteSource("church.org/two.html", TableLayoutPage("Second"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var selection = SelectContent(page.Document!);

        var result = _detector.Detect(
            templates,
            pages,
            page,
            Classify(page, selection),
            selection);

        Assert.Contains(result.ExcludedElements, element =>
            element.TagName.Equals("TABLE", StringComparison.OrdinalIgnoreCase) &&
            element.ClassList.Contains("site-navigation"));
        Assert.DoesNotContain(result.ExcludedElements, element =>
            element.ClassList.Contains("article-table") ||
            element.TextContent.Contains("historical article text", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Decisions, decision =>
            decision.Element.ClassList.Contains("article-table") &&
            decision.Disposition == BoilerplateDisposition.Preserve);
    }

    [Fact]
    public async Task RemovesCommentFormAndTrackingFurnitureWithoutRemovingCitations()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", InterfaceAndCitationPage("First"));
        fixture.WriteSource("church.org/two.html", InterfaceAndCitationPage("Second"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var selection = SelectContent(page.Document!);

        var result = _detector.Detect(
            templates,
            pages,
            page,
            Classify(page, selection),
            selection);

        Assert.Contains(result.ExcludedElements, element =>
            element.TagName.Equals("FORM", StringComparison.OrdinalIgnoreCase) ||
            element.ClassList.Contains("comment-form"));
        Assert.DoesNotContain(result.ExcludedElements, element =>
            element.TagName.Equals("CITE", StringComparison.OrdinalIgnoreCase) ||
            element.TextContent.Contains("Historical source", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Decisions, decision =>
            decision.Element.TagName.Equals("CITE", StringComparison.OrdinalIgnoreCase) &&
            decision.Disposition == BoilerplateDisposition.Preserve);
    }

    [Fact]
    public async Task RepeatedDocumentNoteInFooterIsNotExcludedBasedOnLocationAndRecurrenceAlone()
    {
        const string note = "A private family recollection written in 1899 and preserved with this document.";
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", PageWithFooterNote("First", note));
        fixture.WriteSource("church.org/two.html", PageWithFooterNote("Second", note));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var selection = SelectContent(page.Document!);

        var result = _detector.Detect(
            templates,
            pages,
            page,
            Classify(page, selection),
            selection);

        var footer = Assert.Single(result.Decisions.Where(decision =>
            decision.Element.TagName.Equals("FOOTER", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(BoilerplateDisposition.NeedsReview, footer.Disposition);
        Assert.DoesNotContain(result.ExcludedElements, element =>
            element.TagName.Equals("FOOTER", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RepeatedFooterWithAuthorAndCitationIsNotAutomaticallyExcluded()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", PageWithAttributedFooter("First"));
        fixture.WriteSource("church.org/two.html", PageWithAttributedFooter("Second"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var selection = SelectContent(page.Document!);

        var result = _detector.Detect(
            templates,
            pages,
            page,
            Classify(page, selection),
            selection);

        var footer = Assert.Single(result.Decisions.Where(decision =>
            decision.Element.TagName.Equals("FOOTER", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(BoilerplateDisposition.NeedsReview, footer.Disposition);
        Assert.Contains(footer.Evidence, item => item.Signal == "document-role-text");
        Assert.Contains(footer.Evidence, item => item.Signal == "repeated-template-structure");
        Assert.DoesNotContain(result.ExcludedElements, element =>
            element.TagName.Equals("FOOTER", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task PreservesLinkHeavyTopicalIndexAndItsLinksForReview()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/index-one.html", TopicalIndexPage("First"));
        fixture.WriteSource("church.org/index-two.html", TopicalIndexPage("Second"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("index-one.html", StringComparison.Ordinal));
        var configuration = new ExtractorConfiguration();
        var pipeline = new PageExtractionPipeline();

        var analysis = pipeline.Analyze(page, inventory, pages, templates, configuration);
        var index = Assert.Single(analysis.Boilerplate.Decisions.Where(decision =>
            decision.Element.ClassList.Contains("topic-index")));
        var output = pipeline.Convert(
            page,
            analysis,
            fixture.SourceRoot,
            preserveImages: false,
            missingImageAction: "preserve");

        Assert.Equal(BoilerplateDisposition.NeedsReview, index.Disposition);
        Assert.Contains(index.Evidence, item => item.Signal == "index-like-link-collection");
        Assert.DoesNotContain(analysis.Boilerplate.ExcludedElements, element =>
            element.ClassList.Contains("topic-index"));
        Assert.Contains("Faith and spiritual formation", output.Markdown, StringComparison.Ordinal);
        Assert.Contains("Historical people and places", output.Markdown, StringComparison.Ordinal);
        Assert.Contains("Worship and assembly", output.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExcludesRepeatedSingleLinkHomeGraphicOnlyWithTemplateEvidence()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", SingleLinkHomeGraphicPage("First"));
        fixture.WriteSource("church.org/two.html", SingleLinkHomeGraphicPage("Second"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var selection = SelectContent(page.Document!);

        var result = _detector.Detect(
            templates,
            pages,
            page,
            Classify(page, selection),
            selection);

        var navigation = Assert.Single(result.Decisions.Where(decision =>
            decision.Element.TagName.Equals("NAV", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(BoilerplateDisposition.Exclude, navigation.Disposition);
        Assert.Contains(navigation.Evidence, item => item.Signal == "single-link-navigation");
        Assert.Contains(navigation.Evidence, item => item.Signal == "repeated-template-structure");
    }

    [Fact]
    public async Task PreservesArticleSpecificReferenceLinks()
    {
        using var fixture = new BoilerplateFixture();
        fixture.WriteSource("church.org/one.html", ArticleWithReferencesPage("First"));
        fixture.WriteSource("church.org/two.html", ArticleWithReferencesPage("Second"));
        var (inventory, pages) = await fixture.LoadSiteAsync("church.org");
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = pages.Single(result => result.SourceRelativePath.EndsWith("one.html", StringComparison.Ordinal));
        var configuration = new ExtractorConfiguration();
        var pipeline = new PageExtractionPipeline();

        var analysis = pipeline.Analyze(page, inventory, pages, templates, configuration);
        var references = Assert.Single(analysis.Boilerplate.Decisions.Where(decision =>
            decision.Element.ClassList.Contains("source-references")));
        var output = pipeline.Convert(
            page,
            analysis,
            fixture.SourceRoot,
            preserveImages: false,
            missingImageAction: "preserve");

        Assert.NotEqual(BoilerplateDisposition.Exclude, references.Disposition);
        Assert.Contains(references.Evidence, item => item.Signal == "document-role-text");
        Assert.Contains("Original source record", output.Markdown, StringComparison.Ordinal);
        Assert.Contains("Published citation", output.Markdown, StringComparison.Ordinal);
        Assert.Contains("Historical reference", output.Markdown, StringComparison.Ordinal);
    }

    private static ContentCandidateSelectionResult SelectContent(IDocument document)
    {
        var configuration = new ExtractorConfiguration();
        var resolution = new PageConfigurationResolver().Resolve(configuration, new PageMatchContext
        {
            WebsiteName = "test",
            SourceDirectory = "test",
            RelativeSourcePath = "page.html",
            Document = document
        });
        return new ContentCandidateScoringService().Select(document, resolution);
    }

    private static ErrorPageClassificationResult Classify(
        HtmlDocumentLoadResult page,
        ContentCandidateSelectionResult? selection) =>
        new ErrorPageClassifier().Classify(
            page.SourceRelativePath,
            page.Document,
            new ExtractorConfiguration(),
            selection,
            page.Diagnostics);

    private static bool IsUsable(HtmlDocumentLoadResult page) =>
        page.Document is not null && page.IsSuccessful && !page.RequiresReview;

    private static PageConfigurationResolution ResolveExcludeConfiguration(
        WebsiteHtmlFileInventory inventory,
        HtmlDocumentLoadResult page,
        string selector)
    {
        var configuration = new ExtractorConfiguration { ConfigVersion = 1 };
        configuration.Profiles["configured"] = new ExtractionProfile
        {
            ExcludeSelectors = new List<string> { selector }
        };
        configuration.Websites.Add(new WebsiteConfiguration
        {
            Name = inventory.Website.Name,
            Profile = "configured"
        });
        return new PageConfigurationResolver().Resolve(configuration, new PageMatchContext
        {
            WebsiteName = inventory.Website.Name,
            SourceDirectory = inventory.Website.SourceDirectory,
            RelativeSourcePath = page.SourceRelativePath,
            Document = page.Document
        });
    }

    private static string ArticlePage(
        string title,
        string paragraph,
        bool includeCustomBlock = false,
        bool includeSidebar = false) => $$"""
        <!doctype html>
        <html>
          <body>
            <header class="site-header"><nav class="primary-nav"><a href="/">Home</a><a href="/about">About</a><a href="/contact">Contact</a></nav></header>
            <main role="main">
              <article class="article-content">
                <h1>{{title}}</h1>
                <p>{{paragraph}}</p>
                <p>A second article paragraph provides further historical detail for readers.</p>
              </article>
              {{(includeCustomBlock ? "<div class=\"custom-exclude\">A specifically configured element.</div>" : string.Empty)}}
              {{(includeSidebar ? "<aside class=\"site-sidebar\"><h2>Related articles</h2><nav><a href=\"/topic\">Topic links</a><a href=\"/archive\">Archive</a></nav></aside>" : string.Empty)}}
            </main>
            <footer class="site-footer"><span>© 2026 Example Archive.</span><a href="/contact">Contact the archive</a></footer>
          </body>
        </html>
        """;

    private static string TemplateArticlePage(string title) => $$"""
        <!doctype html>
        <html>
          <body>
            <header class="site-header"><nav class="primary-nav"><a href="/">Home</a><a href="/about">About</a><a href="/contact">Contact</a></nav></header>
            <main role="main"><article id="story" class="article story">
              <h1>{{title}}</h1>
              <p>{{LongProse}}</p>
              <p>A second paragraph appears in each historical article.</p>
            </article></main>
            <footer class="site-footer"><span>© 2026 Example Archive.</span><a href="/contact">Contact the archive</a></footer>
          </body>
        </html>
        """;

    private static string TemplateListingPage(string title) => $$"""
        <!doctype html>
        <html>
          <body>
            <header class="site-header"><nav class="primary-nav"><a href="/">Home</a><a href="/about">About</a><a href="/contact">Contact</a></nav></header>
            <main role="main"><section class="listing">
              <h1>{{title}}</h1>
              <ul><li><a href="/first">First destination</a></li><li><a href="/second">Second destination</a></li></ul>
            </section></main>
            <footer class="site-footer"><span>© 2026 Example Archive.</span><a href="/contact">Contact the archive</a></footer>
          </body>
        </html>
        """;

    private static string PageWithFooterNote(string title, string note) => $$"""
        <!doctype html>
        <html>
          <body>
            <main><article><h1>{{title}}</h1><p>{{LongProse}}</p></article></main>
            <footer class="page-note">{{note}}</footer>
          </body>
        </html>
        """;

    private static string PageWithAttributedFooter(string title) => $$"""
        <!doctype html>
        <html>
          <body>
            <main><article><h1>{{title}}</h1><p>{{LongProse}}</p></article></main>
            <footer class="site-footer">
              <p>Author attribution: Prepared by the Greenfield Historical Society.</p>
              <p>Source citation: Reprinted from the June 1920 collection.</p>
              <nav class="footer-navigation">
                <a href="/">Home</a><a href="/sermons">Sermons</a><a href="/about">About the archive</a>
              </nav>
            </footer>
          </body>
        </html>
        """;

    private static string TopicalIndexPage(string title) => $$"""
        <!doctype html>
        <html>
          <body>
            <main>
              <h1>Topical Index</h1>
              <p>This alphabetical index directs readers to historical subjects throughout the archive. Choose a topic to find the original documents and their sources.</p>
              <p>The entries are organized for research and are part of the document, not site-wide navigation.</p>
              <nav class="topic-index">
                <h2>Browse subjects</h2>
                <ul>
                  <li><a href="/faith">Faith and spiritual formation</a></li>
                  <li><a href="/history">Historical people and places</a></li>
                  <li><a href="/worship">Worship and assembly</a></li>
                  <li><a href="/scripture">Scripture and interpretation</a></li>
                  <li><a href="/community">Community and service</a></li>
                  <li><a href="/ethics">Ethics and daily life</a></li>
                </ul>
              </nav>
              <p>Each subject points to a different document and preserves its own historical context.</p>
              <p>{{title}} is a synthetic page variation for template recurrence testing.</p>
            </main>
          </body>
        </html>
        """;

    private static string SingleLinkHomeGraphicPage(string title) => $$"""
        <!doctype html>
        <html>
          <body>
            <nav><a href="/"><img src="/images/home.gif" alt="Home"></a></nav>
            <main><article><h1>{{title}}</h1><p>{{LongProse}}</p></article></main>
          </body>
        </html>
        """;

    private static string ArticleWithReferencesPage(string title) => $$"""
        <!doctype html>
        <html>
          <body>
            <main><article class="article-content">
              <h1>{{title}}</h1>
              <p>{{LongProse}}</p>
              <p>This discussion preserves its references as part of the article and links each source directly.</p>
              <h2>Sources and references</h2>
              <ul class="source-references">
                <li><a href="/source">Original source record</a></li>
                <li><a href="/citation">Published citation</a></li>
                <li><a href="/reference">Historical reference</a></li>
              </ul>
            </article></main>
          </body>
        </html>
        """;

    private static string TableLayoutPage(string title) => $$"""
        <!doctype html>
        <html>
          <body>
            <table class="site-navigation">
              <tr><td><a href="/home">Home</a></td><td><a href="/about">About</a></td></tr>
              <tr><td><a href="/contact">Contact</a></td><td><a href="/history">History</a></td></tr>
            </table>
            <main role="main"><article class="article-content">
              <table class="article-table">
                <tr><td>
                  <h1>{{title}}</h1>
                  <p>This historical article text remains meaningful and must be preserved.</p>
                  <p>{{LongProse}}</p>
                </td></tr>
              </table>
            </article></main>
          </body>
        </html>
        """;

    private static string InterfaceAndCitationPage(string title) => $$"""
        <!doctype html>
        <html>
          <body>
            <header class="site-header"><nav><a href="/">Home</a><a href="/archive">Archive</a></nav></header>
            <main><article>
              <h1>{{title}}</h1>
              <p>{{LongProse}}</p>
              <p><cite>Historical source: The local archive, volume two.</cite></p>
            </article></main>
            <form class="comment-form"><input name="comment"><button>Post a comment</button></form>
            <footer class="site-footer">Copyright 2026 Example Archive.</footer>
          </body>
        </html>
        """;

    private static string LegacyPage(string layout, string title)
    {
        var article = layout switch
        {
            "multi-table" => $$"""
                <main><table class="archive-layout"><tbody><tr><td><h1>{{title}}</h1><p>{{LongProse}}</p></td><td>Document-specific note.</td></tr></tbody></table></main>
                """,
            "single-cell-table" => $$"""
                <main><table class="archive-layout"><tbody><tr><td><h1>{{title}}</h1><p>{{LongProse}}</p></td></tr></tbody></table></main>
                """,
            "body-direct" => $$"""
                <h1>{{title}}</h1>{{LongProse}}
                """,
            "nested-content" => $$"""
                <main><div class="content-wrapper"><article class="article-content"><section><h1>{{title}}</h1><p>{{LongProse}}</p></section></article></div></main>
                """,
            _ => throw new ArgumentOutOfRangeException(nameof(layout), layout, "Unknown synthetic layout.")
        };

        return $$"""
            <!doctype html>
            <html>
              <body>
                <header class="site-header"><nav class="primary-nav"><a href="/">Home</a><a href="/about">About</a><a href="/contact">Contact</a></nav></header>
                {{article}}
                <footer class="site-footer"><span>© 2026 Example Archive.</span><a href="/contact">Contact the archive</a></footer>
              </body>
            </html>
            """;
    }

    private sealed class BoilerplateFixture : IDisposable
    {
        private readonly string _root = Path.Combine(
            Path.GetTempPath(),
            $"WebsiteMarkdownExtractor.BoilerplateTests-{Guid.NewGuid():N}");

        public string SourceRoot { get; }
        public string OutputRoot { get; }

        public BoilerplateFixture()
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
            var collection = new WebsiteDiscoveryService().Discover(SourceRoot);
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
