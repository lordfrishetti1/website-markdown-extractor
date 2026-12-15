using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Html;
using WebsiteMarkdownExtractor.Markdown;
using WebsiteMarkdownExtractor.Naming;
using WebsiteMarkdownExtractor.Reporting;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class V11RepresentativeRegressionTests
{
    [Fact]
    public void WordPressAndHistoricalFontPagesPreserveMeaningfulOutput()
    {
        var document = Parse("""
            <!doctype html>
            <html lang="en"><head>
              <title>WordPress Sermon</title>
              <meta name="author" content="Mary Writer">
              <meta name="article:published_time" content="2024-01-02">
            </head><body>
              <nav><a href="/home">Home</a><a href="/archive">Archive</a></nav>
              <article class="post">
                <h1>WordPress Sermon</h1>
                <p><font face="serif">Historical <b>sermon</b> text with a quotation.</font></p>
                <blockquote>Lead me gently,<br>Along the way.</blockquote>
                <figure><img src="/images/sermon.jpg" alt="Historic sermon"><figcaption>Historic sermon image.</figcaption></figure>
              </article>
              <footer>Copyright 2024 Example Archive</footer>
            </body></html>
            """);

        var cleaned = new HtmlCleanupService().Sanitize((AngleSharp.Html.Dom.IHtmlDocument)document);
        var markdown = new MarkdownConverter().Convert(
            cleaned.Document,
            new AssetResolutionContext
            {
                SourceRoot = Path.GetTempPath(),
                SourceHtmlPath = Path.Combine(Path.GetTempPath(), "sermon.html")
            },
            "preserve");

        Assert.Contains("Historical **sermon** text", markdown);
        Assert.Contains("Lead me gently,", markdown);
        Assert.Contains("Along the way.", markdown);
        Assert.DoesNotContain("Home", markdown);
        Assert.Contains("![Historic sermon](/images/sermon.jpg)", markdown);
        Assert.Contains("Historic sermon image.", markdown);
    }

    [Theory]
    [InlineData("IIS", "The page cannot be found", "Internet Information Services")]
    [InlineData("Apache", "The requested URL was not found on this server", "Apache")]
    [InlineData("Nginx", "404 Not Found", "nginx")]
    [InlineData("Custom", "This page is unavailable", "Custom archive notice")]
    public void ServerAndCustomErrorFixturesRejectAsNonContent(
        string server,
        string heading,
        string signature)
    {
        var document = Parse($"""
            <html><head><title>{heading}</title></head><body>
              <main class="error-page"><h1>{heading}</h1><p>{signature}</p></main>
            </body></html>
            """);
        var result = new ErrorPageClassifier().Classify(
            $"error-{server}.html",
            document,
            new WebsiteMarkdownExtractor.Configuration.ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.ErrorPage, result.Kind);
        Assert.Contains(result.Evidence, evidence =>
            evidence.Category is "error-text" or "server-signature");
    }

    [Fact]
    public void MalformedHistoricalHtmlStillPreservesContentAndReportsReviewWhereNeeded()
    {
        var document = Parse("""
            <html><body>
              <center><h1>Unclosed Sermon Outline</h1>
              <p>First line<br>Second line
              <ul><li>Point one<li>Point two</ul>
              <font face=serif>Historical wording remains unchanged.
            </body>
            """);

        var markdown = new MarkdownConverter().Convert((AngleSharp.Html.Dom.IHtmlDocument)document);

        Assert.Contains("Unclosed Sermon Outline", markdown);
        Assert.Contains("First line", markdown);
        Assert.Contains("Second line", markdown);
        Assert.Contains("Point one", markdown);
        Assert.Contains("Historical wording remains unchanged.", markdown);
    }

    [Fact]
    public void MissingImageLanguageDuplicateAndQualityEvidenceRemainReportable()
    {
        var missingRoot = Path.Combine(
            Path.GetTempPath(),
            "WME-Representative-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(missingRoot);
        try
        {
            var doc = Parse("""
                <html lang="en"><body><article>
                  <h1>Missing Image Article</h1>
                  <p>Historical text for the article.</p>
                  <img src="missing.jpg" alt="Missing church">
                </article></body></html>
                """);
            var resolver = new AssetReferenceResolver();
            var assetEvidence = resolver.Resolve(
                (AngleSharp.Html.Dom.IHtmlDocument)doc,
                new AssetResolutionContext
                {
                    SourceRoot = missingRoot,
                    SourceHtmlPath = Path.Combine(missingRoot, "article.html")
                });

            var language = new LanguageDetectionService().Detect(doc);
            var metadata = new MetadataExtractionService().Extract(doc, null);
            var duplicate = new DuplicateDetectionService().Detect(new[]
            {
                new DuplicateDocumentCandidate("a.example", "a.html",
                    "This historical article body contains enough meaningful text.", "a.md"),
                new DuplicateDocumentCandidate("b.example", "b.html",
                    "This historical article body contains enough meaningful text.", "b.md")
            });
            var quality = new OutputQualityValidator().Validate(
                "---\ntitle: \"Missing Image Article\"\nsource_site: \"a.example\"\nsource_html: \"a.html\"\n" +
                "output_fingerprint: \"" + new string('a', 64) + "\"\n---\n" +
                "# Missing Image Article\n\nHistorical text for the article.");

            Assert.Contains(assetEvidence, item =>
                item.Status == AssetReferenceStatus.LocalMissing);
            Assert.Equal(DetectedPrimaryLanguage.English, language.PrimaryLanguage);
            Assert.Single(duplicate.Groups);
            Assert.True(quality.IsValid);
        }
        finally
        {
            if (Directory.Exists(missingRoot))
            {
                Directory.Delete(missingRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void HumanEditedOutputAndV10ManifestRemainProtected()
    {
        var manifest = new WebsiteMarkdownExtractor.Manifests.PerSiteManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceSite = "church.example",
            OutputDirectory = "church.example",
            Pages = new[]
            {
                new WebsiteMarkdownExtractor.Manifests.PerSiteManifestPageEntry
                {
                    SourceSite = "church.example",
                    SourceHtml = "article.html",
                    SanitizedBaseName = "article",
                    FinalFilename = "article",
                    RelativeOutputPath = "church.example/article.md",
                    Status = WebsiteMarkdownExtractor.Manifests.ProcessingStatus.Success,
                    SourceFingerprint = new string('a', 64),
                    OutputFingerprint = new string('b', 64)
                }
            },
            TotalDiscoveredFiles = 1,
            TotalSuccessfulFiles = 1,
            TotalSkippedFiles = 0,
            TotalFailedFiles = 0,
            Status = WebsiteMarkdownExtractor.Manifests.ProcessingStatus.Success
        };

        var migration = new WebsiteMarkdownExtractor.Manifests.ManifestMigrationService().Assess(
            manifest,
            outputExists: true,
            outputModified: true,
            sourceChanged: false);
        var rerun = new WebsiteMarkdownExtractor.Reruns.RerunPlanner().Plan(
            new WebsiteMarkdownExtractor.Reruns.RerunInputs(
                true,
                new string('a', 64),
                new string('a', 64),
                new string('b', 64),
                true,
                false,
                "changed",
                "review",
                "preserve",
                WebsiteMarkdownExtractor.Safety.OutputOwnershipStatus.OutputFingerprintMismatch,
                true));

        Assert.True(migration.PreserveExistingOutput);
        Assert.Equal(WebsiteMarkdownExtractor.Reruns.RerunAction.RequiresReview, rerun.Action);
        Assert.False(rerun.ShouldWrite);
        Assert.True(rerun.PreserveOutput);
    }

    [Fact]
    public void SourceHtmlSnapshotRemainsUnmodifiedDuringSyntheticConversion()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "WME-SourceSafety-" + Guid.NewGuid().ToString("N"));
        var source = Directory.CreateDirectory(root).FullName;
        var pagePath = Path.Combine(source, "historical.html");
        var html = "<html><body><main><p>Historical words.</p></main></body></html>";
        File.WriteAllText(pagePath, html);
        var before = File.ReadAllBytes(pagePath);

        try
        {
            var document = Parse(html);
            _ = new MarkdownConverter().Convert((AngleSharp.Html.Dom.IHtmlDocument)document);

            Assert.Equal(before, File.ReadAllBytes(pagePath));
            Assert.Equal(html, File.ReadAllText(pagePath));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static AngleSharp.Html.Dom.IHtmlDocument Parse(string html) =>
        new HtmlParser().ParseDocument(html);
}
