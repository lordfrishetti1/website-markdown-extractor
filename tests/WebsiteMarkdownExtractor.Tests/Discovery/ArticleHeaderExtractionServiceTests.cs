using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Discovery;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class ArticleHeaderExtractionServiceTests
{
    [Fact]
    public void ExtractsStyledArticleHeaderAndRetainsDistinctPublicationAndModificationDates()
    {
        var document = Parse("""
            <html><head>
              <meta property="article:published_time" content="2009-10-14">
              <meta property="article:modified_time" content="2010-02-01">
            </head><body><article>
              <div style="font-size:24px;font-weight:bold">A Member of The Body</div>
              <div style="font-size:14px">
                Tuesday, October 13, 2009 at 9:59AM<br>
                Jeff Smith in Church Life
              </div>
              <div><p>The article body preserves its exact wording and meaningful details.</p></div>
            </article></body></html>
            """);

        var header = new ArticleHeaderExtractionService().Extract(document);
        var metadata = new MetadataExtractionService().Extract(document, null, header);

        Assert.Equal("A Member of The Body", header.Title);
        Assert.Equal("Jeff Smith", metadata.Author);
        Assert.Equal("2009-10-14", metadata.PublicationDate);
        Assert.Equal("2010-02-01", metadata.ModificationDate);
        Assert.Equal("Church Life", metadata.Category);
        Assert.True(metadata.HasArticleHeaderConflict);
        Assert.False(metadata.CanSeparateHeaderMetadata);
        Assert.Contains(metadata.Evidence, item =>
            item.Signal == "article-header-date-conflict" &&
            item.Confidence == MetadataConfidenceCategory.Low);
    }

    [Fact]
    public void PreservesFullVisibleDateAndTimeWhenStructuredPublicationDateIsAbsent()
    {
        var document = Parse("""
            <html><body><article>
              <div style="font-size:24px;font-weight:bold">A Member of The Body</div>
              <div style="font-size:14px">
                Tuesday, October 13, 2009 at 9:59AM<br>
                Jeff Smith in Church Life
              </div>
              <div><p>The article body remains separate from its header.</p></div>
            </article></body></html>
            """);

        var header = new ArticleHeaderExtractionService().Extract(document);
        var metadata = new MetadataExtractionService().Extract(document, null, header);

        Assert.Equal("Tuesday, October 13, 2009 at 9:59AM", metadata.PublicationDate);
        Assert.Equal(metadata.PublicationDate, metadata.OriginalDateText);
        Assert.Equal("Jeff Smith", metadata.Author);
        Assert.Equal("Church Life", metadata.Category);
        Assert.True(metadata.CanSeparateHeaderMetadata);
        Assert.Contains(metadata.Evidence, item => item.Signal == "article-header-date");
        Assert.Contains(metadata.Evidence, item => item.Signal == "article-header-byline");
        Assert.Contains(metadata.Evidence, item => item.Signal == "article-header-category");
        Assert.Contains(metadata.Evidence, item =>
            item.Signal == "article-header-category" &&
            item.Description.Contains("div:nth-of-type", StringComparison.Ordinal));
    }

    [Fact]
    public void KeepsVisibleTimeAlongsideMatchingStructuredPublicationDate()
    {
        var document = Parse("""
            <html><head>
              <meta property="article:published_time" content="2009-10-13">
            </head><body><article>
              <div style="font-size:24px;font-weight:bold">A Member of The Body</div>
              <div style="font-size:14px">
                Tuesday, October 13, 2009 at 9:59AM<br>
                Jeff Smith in Church Life
              </div>
              <p>Article body text.</p>
            </article></body></html>
            """);

        var header = new ArticleHeaderExtractionService().Extract(document);
        var metadata = new MetadataExtractionService().Extract(document, null, header);

        Assert.Equal("2009-10-13", metadata.PublicationDate);
        Assert.Equal("Tuesday, October 13, 2009 at 9:59AM", metadata.OriginalDateText);
        Assert.False(metadata.HasArticleHeaderConflict);
        Assert.True(metadata.CanSeparateHeaderMetadata);
        Assert.DoesNotContain(metadata.Evidence, item => item.Signal == "article-header-date-conflict");
    }

    [Fact]
    public void DoesNotInferCategoryOrPromoteQuotedAuthorWithoutHeaderEvidence()
    {
        var document = Parse("""
            <html><body><article>
              <div style="font-size:24px;font-weight:bold">An Uncertain Account</div>
              <div style="font-size:14px">October 13, 2009</div>
              <blockquote><cite>Ancient Writer</cite> is quoted in this article.</blockquote>
              <p>The body retains this quoted attribution as ordinary content.</p>
            </article></body></html>
            """);

        var header = new ArticleHeaderExtractionService().Extract(document);
        var metadata = new MetadataExtractionService().Extract(document, null, header);

        Assert.Null(metadata.Author);
        Assert.Null(metadata.Category);
        Assert.Equal("October 13, 2009", metadata.PublicationDate);
        Assert.True(metadata.CanSeparateHeaderMetadata);
    }

    private static AngleSharp.Html.Dom.IHtmlDocument Parse(string html) =>
        new HtmlParser().ParseDocument(html);
}
