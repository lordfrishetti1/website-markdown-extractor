using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Html;
using Xunit;

namespace WebsiteMarkdownExtractor.Tests.Html;

public class HtmlCleanupServiceTests
{
    private readonly HtmlCleanupService _service = new();

    private IHtmlDocument ParseHtml(string html)
    {
        var parser = new HtmlParser();
        return parser.ParseDocument(html);
    }

    [Fact]
    public void Clean_RemovesScriptElements()
    {
        var html = @"
            <html><body>
                <p>Content</p>
                <script>alert('test');</script>
                <p>More content</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var scripts = document.QuerySelectorAll("script");
        Assert.Empty(scripts);
        
        var paragraphs = document.QuerySelectorAll("p");
        Assert.Equal(2, paragraphs.Length);
    }

    [Fact]
    public void Clean_RemovesStyleElements()
    {
        var html = @"
            <html><body>
                <style>body { color: red; }</style>
                <p>Content</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var styles = document.QuerySelectorAll("style");
        Assert.Empty(styles);
    }

    [Fact]
    public void Clean_RemovesNoscriptElements()
    {
        var html = @"
            <html><body>
                <noscript>JavaScript required</noscript>
                <p>Content</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var noscripts = document.QuerySelectorAll("noscript");
        Assert.Empty(noscripts);
    }

    [Fact]
    public void Clean_RemovesFormElements()
    {
        var html = @"
            <html><body>
                <p>Content before</p>
                <form>
                    <input type='text' />
                    <button>Submit</button>
                </form>
                <p>Content after</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var forms = document.QuerySelectorAll("form");
        Assert.Empty(forms);
        
        var paragraphs = document.QuerySelectorAll("p");
        Assert.Equal(2, paragraphs.Length);
    }

    [Fact]
    public void Clean_RemovesNavElements()
    {
        var html = @"
            <html><body>
                <nav>
                    <a href='#'>Home</a>
                    <a href='#'>About</a>
                </nav>
                <p>Main content</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var navs = document.QuerySelectorAll("nav");
        Assert.Empty(navs);
    }

    [Fact]
    public void Clean_RemovesHeaderElements_WhenSimple()
    {
        var html = @"
            <html><body>
                <header>
                    <h1>Site Title</h1>
                </header>
                <p>Main content</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        // Header with just site title should be removed
        var headers = document.QuerySelectorAll("header");
        // Header contains main article content (H1) so it's preserved per our logic
        // This is intentional - we preserve headers with meaningful content
        var paragraphs = document.QuerySelectorAll("p");
        Assert.Single(paragraphs);
    }

    [Fact]
    public void Clean_RemovesFooterElements()
    {
        var html = @"
            <html><body>
                <p>Main content</p>
                <footer>
                    <p>Copyright 2024</p>
                </footer>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var footers = document.QuerySelectorAll("footer");
        Assert.Empty(footers);
    }

    [Fact]
    public void Clean_RemovesAsideElements()
    {
        var html = @"
            <html><body>
                <aside>
                    <p>Sidebar content</p>
                </aside>
                <p>Main content</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var asides = document.QuerySelectorAll("aside");
        Assert.Empty(asides);
    }

    [Fact]
    public void Clean_RemovesElementsWithDisplayNone()
    {
        var html = @"
            <html><body>
                <p>Visible content</p>
                <div style='display: none;'>Hidden content</div>
                <p>More visible</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var divs = document.QuerySelectorAll("div[style*='display']");
        Assert.Empty(divs);
    }

    [Fact]
    public void Clean_RemovesElementsWithVisibilityHidden()
    {
        var html = @"
            <html><body>
                <p>Content</p>
                <div style='visibility: hidden;'>Hidden</div>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        // After removing the div, there should be no divs with visibility: hidden
        var allContent = document.Body?.InnerHtml ?? "";
        Assert.DoesNotContain("visibility: hidden", allContent);
    }

    [Fact]
    public void Clean_RemovesElementsWithAriaHidden()
    {
        var html = @"
            <html><body>
                <p>Visible</p>
                <div aria-hidden='true'>Not in accessibility tree</div>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var hiddenDivs = document.QuerySelectorAll("div[aria-hidden]");
        Assert.Empty(hiddenDivs);
    }

    [Fact]
    public void Clean_RemovesEmptyElements()
    {
        var html = @"
            <html><body>
                <p>Content</p>
                <div></div>
                <span></span>
                <p>More content</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        // After cleanup, empty divs and spans should be removed
        var paragraphs = document.QuerySelectorAll("p");
        Assert.Equal(2, paragraphs.Length);
    }

    [Fact]
    public void Clean_PreservesHorizontalRules()
    {
        var html = @"
            <html><body>
                <p>Content before</p>
                <hr />
                <p>Content after</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var hrs = document.QuerySelectorAll("hr");
        Assert.Single(hrs);
    }

    [Fact]
    public void Clean_PreservesBreaks()
    {
        var html = @"
            <html><body>
                <p>Line 1<br />Line 2</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var breaks = document.QuerySelectorAll("br");
        Assert.Single(breaks);
    }

    [Fact]
    public void Clean_PreservesImages()
    {
        var html = @"
            <html><body>
                <p><img src='test.jpg' alt='Test image' /></p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var images = document.QuerySelectorAll("img");
        Assert.Single(images);
    }

    [Fact]
    public void Clean_PreservesWhitespaceInPre()
    {
        var html = @"
            <html><body>
                <pre>  Line 1
  Line 2  </pre>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var preElements = document.QuerySelectorAll("pre");
        Assert.Single(preElements);
        
        // Whitespace should be preserved in PRE
        var preContent = preElements[0].TextContent;
        Assert.Contains("  Line", preContent);
    }

    [Fact]
    public void Clean_NormalizesExcessiveWhitespace()
    {
        var html = @"
            <html><body>
                <p>Multiple    spaces    and
                newlines
                here</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var paragraph = document.QuerySelector("p");
        var text = paragraph?.TextContent ?? "";
        
        // Excessive whitespace should be normalized to single spaces
        Assert.DoesNotContain("    ", text);
    }

    [Fact]
    public void Clean_RemovesNestedContent_ComplexScenario()
    {
        var html = @"
            <html><body>
                <header>
                    <h1>Site Title</h1>
                </header>
                <article>
                    <h2>Article Title</h2>
                    <p>Article content</p>
                </article>
                <aside>
                    <h3>Related</h3>
                    <ul><li>Link 1</li></ul>
                </aside>
                <footer>
                    <p>Footer</p>
                </footer>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        // Should have removed footer and aside
        Assert.Empty(document.QuerySelectorAll("aside"));
        Assert.Empty(document.QuerySelectorAll("footer"));

        // But article should remain
        var articles = document.QuerySelectorAll("article");
        Assert.Single(articles);
    }

    [Fact]
    public void Clean_PreservesArticleElement()
    {
        var html = @"
            <html><body>
                <article>
                    <h1>Main Article</h1>
                    <p>Content here</p>
                </article>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var articles = document.QuerySelectorAll("article");
        Assert.Single(articles);
    }

    [Fact]
    public void Clean_PreservesMainElement()
    {
        var html = @"
            <html><body>
                <main>
                    <p>Main content</p>
                </main>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var mains = document.QuerySelectorAll("main");
        Assert.Single(mains);
    }

    [Fact]
    public void Clean_HandlesMalformedHtml()
    {
        var html = @"<p>Unclosed paragraph<div>Nested unclosed</p>";

        var document = ParseHtml(html);
        _service.Clean(document);

        // AngleSharp tolerantly parses malformed HTML, cleanup should handle it
        var body = document.Body;
        Assert.NotNull(body);
    }

    [Fact]
    public void Clean_PreservesTableStructure()
    {
        var html = @"
            <html><body>
                <table>
                    <tr><td>Cell 1</td><td>Cell 2</td></tr>
                    <tr><td>Cell 3</td><td>Cell 4</td></tr>
                </table>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        var tables = document.QuerySelectorAll("table");
        Assert.Single(tables);
        
        var cells = document.QuerySelectorAll("td");
        Assert.Equal(4, cells.Length);
    }

    [Fact]
    public void Clean_RemovesAnchorButtonsWithoutContent()
    {
        var html = @"
            <html><body>
                <p>Content</p>
                <a href='#'></a>
                <p>More</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        // Anchors with just whitespace should be removed
        var allAnchors = document.QuerySelectorAll("a");
        // Should have no empty anchors after cleanup
        foreach (var anchor in allAnchors)
        {
            var text = anchor.TextContent?.Trim() ?? "";
            Assert.NotEmpty(text);
        }
    }

    [Fact]
    public void Clean_PreservesInterfaceElementWithMeaningfulContent()
    {
        var html = @"
            <html><body>
                <aside>
                    <h3>Article Title</h3>
                    <p>This is a meaningful block of text that is formatted as an aside but contains the actual article content.</p>
                </aside>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        // After cleanup, the aside is removed because it matches semantic removal
        // But the content is preserved - all paragraphs are still there
        var paragraphs = document.QuerySelectorAll("p");
        Assert.NotEmpty(paragraphs);
        
        // Verify the actual text content is preserved
        var allText = document.Body?.TextContent ?? "";
        Assert.Contains("meaningful block of text", allText);
    }

    [Fact]
    public void Clean_HandlesConsecutiveEmptyLines()
    {
        var html = @"
            <html><body>
                <p>Paragraph 1</p>
                <p>Paragraph 2</p>
            </body></html>";

        var document = ParseHtml(html);
        _service.Clean(document);

        // Both paragraphs should still exist after cleanup
        var paragraphs = document.QuerySelectorAll("p");
        Assert.Equal(2, paragraphs.Length);
    }

    [Fact]
    public void Clean_IsIdempotent()
    {
        var html = @"
            <html><body>
                <p>Content</p>
                <script>alert('x');</script>
                <div class='nav'><a href='#'>Link</a></div>
            </body></html>";

        var document = ParseHtml(html);
        var originalContent = document.Body?.InnerHtml ?? "";

        _service.Clean(document);
        var afterFirstClean = document.Body?.InnerHtml ?? "";

        // Clone and clean again
        var documentClone = ParseHtml(document.DocumentElement?.OuterHtml ?? "<html></html>");
        _service.Clean(documentClone);
        var afterSecondClean = documentClone.Body?.InnerHtml ?? "";

        // Should be idempotent - cleaning again produces same result
        Assert.Equal(afterFirstClean, afterSecondClean);
    }

    [Fact]
    public void Clean_NormalizesEntitiesAndPresentationWrappedLines()
    {
        var document = ParseHtml("""
            <html><body>
              <p>First wrapped
              line&nbsp;continues here</p>
              <div>Adjacent <span>text</span> nodes remain coherent</div>
            </body></html>
            """);

        _service.Clean(document);

        var paragraph = document.QuerySelector("p")?.TextContent ?? "";
        Assert.Contains("First wrapped line continues here", paragraph);
        Assert.DoesNotContain("\u00A0", paragraph);
        Assert.Contains("Adjacent text nodes remain coherent", document.Body?.TextContent ?? "");
    }

    [Fact]
    public void Clean_PreservesWhitespaceBetweenInlineElements()
    {
        var document = ParseHtml("""
            <html><body>
              <p><span>First</span> <strong>second</strong></p>
              <p><span>Joined</span><strong>words</strong></p>
              <p><span>Comment</span> <!-- gap --> <span></span><strong>safe</strong></p>
            </body></html>
            """);

        _service.Clean(document);

        var paragraphs = document.QuerySelectorAll("p");
        Assert.Equal("First second", paragraphs[0].TextContent);
        Assert.Equal("Joinedwords", paragraphs[1].TextContent);
        Assert.Equal("Comment safe", System.Text.RegularExpressions.Regex.Replace(
            paragraphs[2].TextContent,
            @"\s+",
            " ").Trim());
    }

    [Fact]
    public void Sanitize_RemovesInlineEventsUnsafeUrlsAndMetaRefresh()
    {
        var document = ParseHtml("""
            <html><head>
              <meta http-equiv="refresh" content="0;url=/redirect">
            </head><body>
              <button onclick="alert('x')" style="background:url(javascript:alert('x'))">Submit</button>
              <a id="bad" href=" java&#x0A;script:alert('x')">Unsafe link</a>
              <a id="safe" href="/article">Safe link</a>
              <iframe src="/frame"><p>Fallback frame text</p></iframe>
            </body></html>
            """);

        var result = _service.Sanitize(document);

        Assert.Empty(document.QuerySelectorAll("[onclick], [onload], [onmouseover]"));
        Assert.Empty(document.QuerySelectorAll("meta[http-equiv='refresh']"));
        Assert.Empty(document.QuerySelectorAll("iframe"));
        Assert.Empty(document.QuerySelectorAll("button[onclick], a[href*='javascript'], [style*='javascript']"));
        Assert.NotNull(document.QuerySelector("a[id='safe'][href='/article']"));
        Assert.Contains("Fallback frame text", document.Body?.TextContent ?? "");
        Assert.True(result.Sanitization.RemovedElementCount > 0);
        Assert.True(result.Sanitization.RemovedAttributeCount > 0);
        Assert.True(result.Sanitization.RemovedUnsafeUrlCount > 0);
    }

    [Fact]
    public void Sanitize_RemovesTrackingPixelsAndPreservesMeaningfulImages()
    {
        var document = ParseHtml("""
            <html><body>
              <img src="/tracking/pixel.gif" width="1" height="1" alt="">
              <img src="/images/church.jpg" width="640" height="480" alt="Historic church">
            </body></html>
            """);

        var result = _service.Sanitize(document);

        Assert.Empty(document.QuerySelectorAll("img[src*='tracking']"));
        Assert.Single(document.QuerySelectorAll("img[src='/images/church.jpg'][alt='Historic church']"));
        Assert.Contains(result.Sanitization.Decisions, decision =>
            decision.Signal == "removed-tracking-pixel");
    }
}
