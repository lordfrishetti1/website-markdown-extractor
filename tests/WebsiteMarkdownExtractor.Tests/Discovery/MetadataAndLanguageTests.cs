using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class MetadataAndLanguageTests
{
    private readonly MetadataExtractionService _metadata = new();
    private readonly LanguageDetectionService _language = new();

    [Fact]
    public void ExtractsStructuredAuthorPublicationAndModificationMetadata()
    {
        var document = Parse("""
            <html><head>
              <meta name="author" content="John Example">
              <meta name="article:published_time" content="2024-03-14T10:30:00Z">
              <meta name="article:modified_time" content="2024-04-01T12:00:00Z">
            </head><body><article><h1>Test</h1><p>The historical document is preserved.</p></article></body></html>
            """);

        var result = _metadata.Extract(document, null);

        Assert.Equal("John Example", result.Author);
        Assert.Equal("2024-03-14T10:30:00Z", result.PublicationDate);
        Assert.Equal("2024-04-01T12:00:00Z", result.ModificationDate);
        Assert.Equal(MetadataConfidenceCategory.High, result.Confidence);
        Assert.Contains(result.Evidence, item => item.Signal == "author-metadata");
        Assert.Contains(result.Evidence, item => item.Signal == "structured-date");
    }

    [Fact]
    public void ExtractsSchemaOrgJsonLdWithoutInferringMissingMetadata()
    {
        var document = Parse("""
            <html><head>
              <script type="application/ld+json">
              {"@type":"Article","author":{"@type":"Person","name":"Mary Writer"},"datePublished":"2023-05-10","dateModified":"2023-05-12"}
              </script>
            </head><body><article><p>A real article body.</p></article></body></html>
            """);

        var result = _metadata.Extract(document, null);

        Assert.Equal("Mary Writer", result.Author);
        Assert.Equal("2023-05-10", result.PublicationDate);
        Assert.Equal("2023-05-12", result.ModificationDate);
        Assert.False(result.RequiresReview);
    }

    [Fact]
    public void DoesNotMistakeOwnerOrQuotedAuthorForArticleAuthor()
    {
        var document = Parse("""
            <html><body>
              <footer class="publisher-owner">Example Archive Owner</footer>
              <blockquote><cite class="quoted-author">Ancient Writer</cite></blockquote>
              <article><p>A real article body.</p></article>
            </body></html>
            """);

        var result = _metadata.Extract(document, null);

        Assert.Null(result.Author);
        Assert.True(result.RequiresReview);
    }

    [Fact]
    public void PreservesHistoricalDateTextWhenNormalizationIsUncertain()
    {
        var document = Parse("""
            <html><body><article>
              <h1>History</h1>
              <p>Published January 12, 1899 in the local notice.</p>
            </article></body></html>
            """);

        var result = _metadata.Extract(document, null);

        Assert.Equal("January 12, 1899", result.PublicationDate);
        Assert.Equal("January 12, 1899", result.OriginalDateText);
        Assert.Contains(result.Evidence, item => item.Signal == "historical-visible-date");
    }

    [Fact]
    public void DetectsEnglishFromMeaningfulText()
    {
        var document = Parse("""
            <html lang="en"><body><article><p>
            This is a historical article that explains the subject with context and evidence.
            It is written for readers and has information that is useful for this study.
            </p></article></body></html>
            """);

        var result = _language.Detect(document);

        Assert.Equal(DetectedPrimaryLanguage.English, result.PrimaryLanguage);
        Assert.True(result.Confidence >= 0.70);
        Assert.False(result.IsMixed);
    }

    [Theory]
    [InlineData("en", "This English sentence contains enough meaningful words for the archive.", DetectedPrimaryLanguage.English)]
    [InlineData("el", "Ελληνικό κείμενο για την ιστορία και την εκκλησία και την πίστη.", DetectedPrimaryLanguage.Greek)]
    [InlineData("he", "טקסט עברי עם תוכן היסטורי לכנסייה ולמסורת.", DetectedPrimaryLanguage.Hebrew)]
    [InlineData("ar", "نص عربي تاريخي عن الكنيسة والتراث والمذاهب.", DetectedPrimaryLanguage.Arabic)]
    public void DetectsPrimaryLanguageAndUsesHtmlLangOnlyAsEvidence(
        string lang,
        string text,
        DetectedPrimaryLanguage expected)
    {
        var document = Parse($"<html lang=\"{lang}\"><body><article><p>{text}</p></article></body></html>");

        var result = _language.Detect(document);

        Assert.Equal(expected, result.PrimaryLanguage);
        Assert.Contains(result.Evidence, item => item.Signal == "html-lang");
    }

    [Fact]
    public void DetectsMixedEnglishAndOriginalLanguageQuotation()
    {
        var document = Parse("""
            <html lang="en"><body><article><p>
            This English historical article explains the quotation, and the original text follows:
            <blockquote lang="el">Ελληνικό κείμενο για την ιστορία και την εκκλησία και την πίστη.</blockquote>
            </p></article></body></html>
            """);

        var result = _language.Detect(document);

        Assert.True(result.IsMixed);
        Assert.Equal(DetectedPrimaryLanguage.Mixed, result.PrimaryLanguage);
        Assert.True(result.RequiresReview);
    }

    [Fact]
    public void EnglishOnlyPolicyExcludesConfirmedNonEnglishAndReviewsUnknown()
    {
        var document = Parse("<html><body><article><h1>Test</h1><p>Historical document text.</p></article></body></html>");
        var configuration = new ExtractorConfiguration();
        var resolution = new PageConfigurationResolver().Resolve(configuration, new PageMatchContext
        {
            WebsiteName = "test",
            SourceDirectory = "test",
            RelativeSourcePath = "page.html",
            Document = document
        });
        var candidates = new ContentCandidateScoringService().Select(document, resolution);
        var classifier = new ErrorPageClassifier().Classify(
            "page.html",
            document,
            configuration,
            candidates);

        var service = new PageDispositionDecisionService();
        var greek = new LanguageClassificationResult
        {
            PrimaryLanguage = DetectedPrimaryLanguage.Greek,
            Confidence = 0.82
        };
        var unknown = new LanguageClassificationResult
        {
            PrimaryLanguage = DetectedPrimaryLanguage.Unknown,
            Confidence = 0,
            RequiresReview = true
        };

        Assert.Equal(
            PageDispositionDecisionKind.Skipped,
            service.Decide(candidates, classifier, greek, "english-only").Kind);
        Assert.Equal(
            PageDispositionDecisionKind.NeedsReview,
            service.Decide(candidates, classifier, unknown, "english-only").Kind);
    }

    [Fact]
    public void FrontmatterIncludesReliableMetadataAndLanguage()
    {
        var source = new WebsiteMarkdownExtractor.Naming.ProvenanceSource
        {
            SourceSite = "example.org",
            SourceHtml = "article.html",
            Title = "Historic: Article",
            Author = "Mary Writer",
            Date = "2023-05-10",
            PublicationDate = "2023-05-10",
            ModificationDate = "2023-05-12",
            OriginalDateText = "Wednesday, May 10, 2023 at 9:00AM",
            Category = "Church Life",
            Language = "English",
            AuthorConfidence = 0.90,
            DateConfidence = 0.90
        };

        var frontmatter = WebsiteMarkdownExtractor.Naming.FrontmatterWriter.GenerateFrontmatter(
            source,
            new string('a', 64));

        Assert.Contains("author: \"Mary Writer\"", frontmatter);
        Assert.Contains("publication_date:", frontmatter);
        Assert.Contains("modification_date:", frontmatter);
        Assert.Contains("original_date_text: \"Wednesday, May 10, 2023 at 9:00AM\"", frontmatter);
        Assert.Contains("category: \"Church Life\"", frontmatter);
        Assert.Contains("language: \"English\"", frontmatter);
        Assert.Contains("author_confidence:", frontmatter);
    }

    private static AngleSharp.Html.Dom.IHtmlDocument Parse(string html) =>
        new HtmlParser().ParseDocument(html);
}
