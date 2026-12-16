using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class ContentCandidateScoringServiceTests
{
    private static readonly string LongProse = string.Join(
        " ",
        Enumerable.Repeat(
            "The historical document describes its subject in complete sentences with meaningful context and detail.",
            8));

    private readonly ContentCandidateScoringService _scoring = new();
    private readonly PageConfigurationResolver _resolver = new();

    [Fact]
    public void MetadataPresenceDoesNotChangeCandidateSelectionConfidence()
    {
        var withMetadata = Parse(
            "<html><head><title>Article title</title>" +
            "<meta name=\"author\" content=\"John Example\">" +
            "<meta name=\"article:published_time\" content=\"2024-03-14\">" +
            "<meta property=\"og:type\" content=\"article\">" +
            "</head><body><article><h1>Article title</h1>" +
            "<p>" + LongProse + "</p><p>" + LongProse + "</p>" +
            "</article></body></html>");
        var withoutMetadata = Parse(
            "<html><head><title>Article title</title></head><body>" +
            "<article><h1>Article title</h1>" +
            "<p>" + LongProse + "</p><p>" + LongProse + "</p>" +
            "</article></body></html>");

        var withResult = _scoring.Select(withMetadata, Resolve(withMetadata));
        var withoutResult = _scoring.Select(withoutMetadata, Resolve(withoutMetadata));

        var withCandidate = Assert.Single(withResult.SelectedCandidates);
        var withoutCandidate = Assert.Single(withoutResult.SelectedCandidates);
        Assert.Equal(withoutCandidate.Score, withCandidate.Score);
        Assert.DoesNotContain(withCandidate.Evidence,
            evidence => evidence.Name is "title-proximity" or
                        "author-date-metadata" or
                        "structured-article-metadata");
    }

    [Fact]
    public void AggregateSignalsSelectArticleAndRankFormsAndSidebarAsNoise()
    {
        var document = Parse($$"""
            <body>
              <main>
                <article id="article-content" class="sermon-content">
                  <h1>Historical sermon</h1>
                  <p>{{LongProse}}</p>
                  <p>{{LongProse}}</p>
                </article>
              </main>
              <aside class="sidebar">
                <form><input type="search"><button>Search</button></form>
                <nav>
                  <a href="/1">One</a><a href="/2">Two</a><a href="/3">Three</a>
                  <a href="/4">Four</a><a href="/5">Five</a><a href="/6">Six</a>
                </nav>
              </aside>
            </body>
            """);
        var resolution = Resolve(document);

        var result = _scoring.Select(document, resolution);

        Assert.False(result.NeedsReview);
        Assert.Equal(ContentCandidateSelectionSource.GenericFallback, result.Source);
        var selected = Assert.Single(result.SelectedCandidates);
        Assert.Equal("article-content", selected.Element.Id);
        Assert.Contains("document-structure", selected.PositiveEvidenceCategories);
        Assert.Contains("readable-prose", selected.PositiveEvidenceCategories);
        Assert.Contains(selected.Evidence, evidence => evidence.Name == "heading-with-text");
        Assert.Contains(selected.Evidence, evidence => evidence.Name == "multiple-paragraphs");
        var sidebar = Assert.Single(result.Candidates.Where(candidate =>
            candidate.Element.TagName.Equals("ASIDE", StringComparison.OrdinalIgnoreCase)));
        Assert.True(sidebar.Score < selected.Score);
        Assert.Contains(sidebar.Evidence, evidence => evidence.Name == "form-controls");
        Assert.Contains(sidebar.Evidence, evidence => evidence.Name == "high-link-density");
    }

    [Fact]
    public void ContentLikeIdAndClassCanSupportNonSemanticContainers()
    {
        var document = Parse($$"""
            <body>
              <div id="sermon-panel" class="sermon-content historical-text">
                <h1>Lesson title</h1>
                <p>{{LongProse}}</p>
                <p>{{LongProse}}</p>
              </div>
            </body>
            """);
        var resolution = Resolve(document);

        var result = _scoring.Select(document, resolution);

        Assert.False(result.NeedsReview);
        Assert.Equal(ContentCandidateSelectionSource.GenericFallback, result.Source);
        Assert.Equal("sermon-panel", Assert.Single(result.SelectedCandidates).Element.Id);
        Assert.Contains(
            Assert.Single(result.SelectedCandidates).Evidence,
            evidence => evidence.Name == "content-like-identity");
    }

    [Fact]
    public void MainRoleContributesToCandidateEvidence()
    {
        var document = Parse($$"""
            <body>
              <div role="main" class="lesson-content">
                <h1>Lesson title</h1>
                <p>{{LongProse}}</p>
                <p>{{LongProse}}</p>
              </div>
            </body>
            """);

        var result = _scoring.Select(document, Resolve(document));

        Assert.False(result.NeedsReview);
        Assert.Equal("main", Assert.Single(result.SelectedCandidates).Element.GetAttribute("role"));
        Assert.Contains(
            Assert.Single(result.SelectedCandidates).Evidence,
            evidence => evidence.Name == "main-role");
    }

    [Fact]
    public async Task DiscoveredTemplateEvidenceContributesToSelectionWithoutBecomingConfiguration()
    {
        using var fixture = new TemplateFixture();
        fixture.WriteSource("church.org/one.html", ArticlePage("One"));
        fixture.WriteSource("church.org/two.html", ArticlePage("Two"));
        var (inventory, pages) = await fixture.LoadSiteAsync();
        var template = Assert.Single(new TemplateDiscoveryService().Discover(inventory, pages).Templates);
        var document = Parse(ArticlePage("Current"));
        var resolution = Resolve(document);

        var result = _scoring.Select(document, resolution, template);

        Assert.False(result.NeedsReview);
        Assert.Equal(ContentCandidateSelectionSource.DiscoveredTemplate, result.Source);
        Assert.Contains(
            Assert.Single(result.SelectedCandidates).Evidence,
            evidence => evidence.Name == "recurring-template-pattern");
        Assert.Empty(resolution.Profile.ContentSelectors.Value);
    }

    [Fact]
    public void ConfiguredFirstMatchSelectorOrderTakesPrecedenceOverHeuristicRanking()
    {
        var document = Parse($$"""
            <body>
              <article class="first-choice"><h1>Configured first</h1><p>{{LongProse}}</p></article>
              <article class="later-choice"><h1>Configured later</h1><p>{{LongProse}}</p></article>
            </body>
            """);
        var resolution = Resolve(
            document,
            selectors: new[] { ".missing", ".first-choice", ".later-choice" });

        var result = _scoring.Select(document, resolution);

        Assert.False(result.NeedsReview);
        Assert.Equal(ContentCandidateSelectionSource.ConfiguredSelector, result.Source);
        var selected = Assert.Single(result.SelectedCandidates);
        Assert.Equal("first-choice", selected.Element.ClassList.First());
        Assert.Equal(".first-choice", selected.MatchedSelector);
    }

    [Fact]
    public void ConfiguredCombineModeKeepsAllNonNestedSelectorMatches()
    {
        var document = Parse("""
            <body>
              <section class="heading"><h1>Title</h1></section>
              <section class="body"><p>Body content</p></section>
            </body>
            """);
        var resolution = Resolve(
            document,
            selectors: new[] { ".heading", ".body" },
            selectionMode: "combine");

        var result = _scoring.Select(document, resolution);

        Assert.False(result.NeedsReview);
        Assert.Equal(ContentCandidateSelectionSource.ConfiguredSelector, result.Source);
        Assert.Equal(
            new[] { "heading", "body" },
            result.SelectedCandidates.Select(candidate => candidate.Element.ClassList.First()));
    }

    [Fact]
    public void ScoreSelectionRanksConfiguredMatchesUsingTheirEvidence()
    {
        var document = Parse($$"""
            <body>
              <nav class="menu"><a href="/1">One</a><a href="/2">Two</a><a href="/3">Three</a>
                <a href="/4">Four</a><a href="/5">Five</a><a href="/6">Six</a>
              </nav>
              <article class="strong-content"><h1>Article title</h1><p>{{LongProse}}</p><p>{{LongProse}}</p></article>
            </body>
            """);
        var resolution = Resolve(
            document,
            selectors: new[] { ".menu", ".strong-content" },
            selectionMode: "score");

        var result = _scoring.Select(document, resolution);

        Assert.False(result.NeedsReview);
        Assert.Equal(ContentCandidateSelectionSource.ConfiguredSelector, result.Source);
        Assert.Equal("strong-content", Assert.Single(result.SelectedCandidates).Element.ClassList.First());
    }

    [Fact]
    public void RequiredSelectorMissDoesNotAttemptGenericFallback()
    {
        var document = Parse($"<body><main><article><h1>Article</h1><p>{LongProse}</p></article></main></body>");
        var resolution = Resolve(
            document,
            selectors: new[] { ".required-content" },
            requireContentMatch: true);

        var result = _scoring.Select(document, resolution);

        Assert.True(result.NeedsReview);
        Assert.Equal(ContentCandidateSelectionSource.None, result.Source);
        Assert.Empty(result.SelectedCandidates);
        Assert.Contains(result.Diagnostics, message => message.Contains(".required-content", StringComparison.Ordinal));
        Assert.Contains(result.Diagnostics, message => message.Contains("fallback was not attempted", StringComparison.Ordinal));
    }

    [Fact]
    public void MissingNonRequiredSelectorFallsBackToAggregateHeuristics()
    {
        var document = Parse(ArticlePage("Historical article"));
        var resolution = Resolve(document, selectors: new[] { ".missing-content" });

        var result = _scoring.Select(document, resolution);

        Assert.False(result.NeedsReview);
        Assert.Equal(ContentCandidateSelectionSource.GenericFallback, result.Source);
        Assert.Contains(result.Diagnostics, message => message.Contains("Configured content selectors did not match", StringComparison.Ordinal));
    }

    [Fact]
    public void BodyIsSelectedOnlyWhenItIsTheBestSupportedConservativeFallback()
    {
        var document = Parse($$"""
            <body>
              <h1>Document title</h1>
              <p>{{LongProse}}</p>
              <p>{{LongProse}}</p>
            </body>
            """);

        var result = _scoring.Select(document, Resolve(document));

        Assert.False(result.NeedsReview);
        Assert.Equal("BODY", Assert.Single(result.SelectedCandidates).Element.TagName);
        Assert.Contains(result.SelectedCandidates[0].PositiveEvidenceCategories, category =>
            category == "text-block-density");
        Assert.DoesNotContain(result.SelectedCandidates[0].PositiveEvidenceCategories,
            category => category == "document-context");
    }

    [Fact]
    public void HistoricalBodyLayoutWithPlainParagraphsIsAutomaticallySelected()
    {
        var document = Parse($"""
            <html><body background="paper.gif" bgcolor="#FFFFFF">
              <p align="center"><font size="4"><strong>Historical Sermon Title</strong></font></p>
              <p><font><strong>{LongProse}</strong></font></p>
              <p><font><strong>{LongProse}</strong></font></p>
              <p><a href="mailto:author@example.org">author@example.org</a> |
                 <a href="sermons.htm">Back</a></p>
            </body></html>
            """);

        var result = _scoring.Select(document, Resolve(document));

        Assert.False(result.NeedsReview);
        Assert.Equal("BODY", Assert.Single(result.SelectedCandidates).Element.TagName);
        Assert.True(result.Confidence > 0.40);
        Assert.Contains(
            Assert.Single(result.SelectedCandidates).Evidence,
            evidence => evidence.Name == "structural-text-density");
    }

    [Fact]
    public void HistoricalTableAndTdLayoutCanQualifyWithoutSemanticClasses()
    {
        var document = Parse($"""
            <html><body>
              <table border="0" width="80%">
                <tr>
                  <td width="20%"><strong>Site navigation</strong></td>
                  <td width="80%">
                    <h1>Historical Lesson</h1>
                    <p>{LongProse}</p>
                    <p>{LongProse}</p>
                  </td>
                </tr>
              </table>
            </body></html>
            """);

        var result = _scoring.Select(document, Resolve(document));

        Assert.False(result.NeedsReview);
        var selected = Assert.Single(result.SelectedCandidates);
        Assert.True(selected.Element.TagName is "BODY" or "TABLE" or "TD");
        Assert.True(selected.Score >= 48);
    }

    [Fact]
    public void NavigationOnlyHistoricalLayoutRemainsUncertain()
    {
        var document = Parse("""
            <html><body>
              <table><tr><td>
                <a href="one.htm">One</a>
                <a href="two.htm">Two</a>
                <a href="three.htm">Three</a>
                <a href="four.htm">Four</a>
              </td></tr></table>
            </body></html>
            """);

        var result = _scoring.Select(document, Resolve(document));

        Assert.True(result.NeedsReview);
        Assert.Empty(result.SelectedCandidates);
    }

    [Fact]
    public void SingleSemanticSignalDoesNotSelectContentAndWeakPagesRequireReview()
    {
        var document = Parse("<body><main>Welcome.</main></body>");
        var resolution = Resolve(document);

        var result = _scoring.Select(document, resolution);

        Assert.True(result.NeedsReview);
        Assert.Empty(result.SelectedCandidates);
        Assert.Contains(result.Diagnostics, message => message.Contains("aggregate score", StringComparison.Ordinal));
    }

    private PageConfigurationResolution Resolve(
        IDocument document,
        IReadOnlyList<string>? selectors = null,
        string selectionMode = "first-match",
        bool requireContentMatch = false)
    {
        var configuration = new ExtractorConfiguration { ConfigVersion = 1 };
        var website = new WebsiteConfiguration
        {
            Name = "site",
            Match = new WebsiteMatchConfiguration { SourceDirectories = new List<string> { "site" } }
        };
        if (selectors is not null)
        {
            configuration.Profiles["configured"] = new ExtractionProfile
            {
                ContentSelectors = selectors.ToList(),
                ContentSelection = new ContentSelectionConfiguration
                {
                    Mode = selectionMode,
                    Selectors = selectors.ToList()
                }
            };
            website.Profile = "configured";
        }

        if (requireContentMatch)
        {
            website.Overrides.Add(new PageOverrideConfiguration
            {
                Match = new PageMatchConfiguration { Path = "page.html" },
                ContentSelectors = selectors?.ToList() ?? new List<string>(),
                RequireContentMatch = true
            });
        }

        configuration.Websites.Add(website);
        return _resolver.Resolve(configuration, new PageMatchContext
        {
            WebsiteName = "site",
            SourceDirectory = "site",
            RelativeSourcePath = "page.html",
            Document = document
        });
    }

    private static IDocument Parse(string html) => new HtmlParser().ParseDocument(html);

    private static string ArticlePage(string title) => $$"""
        <!doctype html>
        <html>
          <body>
            <header><nav><a href="/">Home</a><a href="/about">About</a></nav></header>
            <main role="main"><article id="article-content" class="sermon-content">
              <h1>{{title}}</h1>
              <p>{{LongProse}}</p>
              <p>{{LongProse}}</p>
            </article></main>
            <footer><a href="/contact">Contact</a></footer>
          </body>
        </html>
        """;

    private sealed class TemplateFixture : IDisposable
    {
        private readonly string _root = Path.Combine(
            Path.GetTempPath(),
            $"WebsiteMarkdownExtractor.CandidateTemplateTests-{Guid.NewGuid():N}");

        public string SourceRoot { get; }
        public string OutputRoot { get; }

        public TemplateFixture()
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
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
    }
}
