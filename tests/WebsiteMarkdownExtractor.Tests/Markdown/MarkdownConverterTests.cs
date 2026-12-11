using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using WebsiteMarkdownExtractor.Markdown;
using Xunit;

namespace WebsiteMarkdownExtractor.Tests.Markdown;

public sealed class MarkdownConverterTests
{
    private readonly MarkdownConverter _converter = new();
    private readonly IBrowsingContext _context = new BrowsingContext(AngleSharp.Configuration.Default);

    private IHtmlDocument ParseHtml(string html)
    {
        var doc = _context.OpenAsync(req => req.Content(html)).Result;
        return (IHtmlDocument)doc;
    }

    #region Heading Tests

    [Fact]
    public void Convert_H1_ProducesHashPrefixedHeading()
    {
        var html = "<h1>Main Title</h1>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("# Main Title", result);
    }

    [Fact]
    public void Convert_H2_ProducesDoubleHashHeading()
    {
        var html = "<h2>Section</h2>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("## Section", result);
    }

    [Fact]
    public void Convert_H3Through6_ProducesCorrectHashes()
    {
        for (int level = 3; level <= 6; level++)
        {
            var tag = $"h{level}";
            var html = $"<{tag}>Heading</{tag}>";
            var doc = ParseHtml(html);
            var result = _converter.Convert(doc);
            var expected = new string('#', level) + " Heading";
            Assert.Contains(expected, result);
        }
    }

    [Fact]
    public void Convert_EmptyHeading_ProducesNoOutput()
    {
        var html = "<h1></h1>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Empty(result);
    }

    [Fact]
    public void Convert_HeadingWithWhitespaceOnly_ProducesNoOutput()
    {
        var html = "<h1>   </h1>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Empty(result);
    }

    #endregion

    #region Paragraph Tests

    [Fact]
    public void Convert_SimpleParagraph_PreservesText()
    {
        var html = "<p>This is a paragraph.</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("This is a paragraph.", result);
    }

    [Fact]
    public void Convert_EmptyParagraph_ProducesNoOutput()
    {
        var html = "<p></p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Empty(result);
    }

    [Fact]
    public void Convert_MultipleBlankLines_AreNormalizedToTwo()
    {
        var html = "<p>First</p><p>Second</p><p>Third</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        // Should have paragraphs separated by exactly one blank line
        var lines = result.Split(new[] { "\n\n" }, StringSplitOptions.None);
        Assert.True(lines.Length >= 2);
    }

    #endregion

    #region Emphasis Tests

    [Fact]
    public void Convert_StrongTag_ProducesDoubleAsterisks()
    {
        var html = "<p>This is <strong>important</strong>.</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("**important**", result);
    }

    [Fact]
    public void Convert_BTag_ProducesDoubleAsterisks()
    {
        var html = "<p>This is <b>bold</b>.</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("**bold**", result);
    }

    [Fact]
    public void Convert_EmTag_ProducesSingleAsterisks()
    {
        var html = "<p>This is <em>emphasized</em>.</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("*emphasized*", result);
    }

    [Fact]
    public void Convert_ITag_ProducesSingleAsterisks()
    {
        var html = "<p>This is <i>italic</i>.</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("*italic*", result);
    }

    [Fact]
    public void Convert_EmptyEmphasis_ProducesNoMarkup()
    {
        var html = "<p>This is <strong></strong>text.</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.DoesNotContain("****", result);
    }

    #endregion

    #region Link Tests

    [Fact]
    public void Convert_LinkWithText_PreservesHref()
    {
        var html = "<a href=\"https://example.com\">Click here</a>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("[Click here](https://example.com)", result);
    }

    [Fact]
    public void Convert_LinkWithRelativeUrl_PreservesPath()
    {
        var html = "<a href=\"/page/content\">Link</a>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("[Link](/page/content)", result);
    }

    [Fact]
    public void Convert_LinkWithoutHref_ReturnsTextOnly()
    {
        var html = "<a>Some text</a>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("Some text", result);
        Assert.DoesNotContain("[]", result);
    }

    [Fact]
    public void Convert_LinkWithoutText_ProducesNoOutput()
    {
        var html = "<a href=\"https://example.com\"></a>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Empty(result);
    }

    [Fact]
    public void Convert_LinkWithEmptyHref_ReturnsTextOnly()
    {
        var html = "<a href=\"\">Link text</a>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("Link text", result);
        Assert.DoesNotContain("[]", result);
    }

    #endregion

    #region Image Tests

    [Fact]
    public void Convert_ImageWithAlt_PreservesSrc()
    {
        var html = "<img src=\"/images/photo.jpg\" alt=\"A photo\">";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("![A photo](/images/photo.jpg)", result);
    }

    [Fact]
    public void Convert_ImageWithoutAlt_ProduceEmptyAlt()
    {
        var html = "<img src=\"/images/photo.jpg\">";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("![](/images/photo.jpg)", result);
    }

    [Fact]
    public void Convert_ImageWithoutSrc_ProducesNoOutput()
    {
        var html = "<img alt=\"A photo\">";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Empty(result);
    }

    [Fact]
    public void Convert_ImageWithRelativePath_PreservesPath()
    {
        var html = "<img src=\"../images/photo.png\" alt=\"Image\">";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("../images/photo.png", result);
    }

    #endregion

    #region List Tests

    [Fact]
    public void Convert_UnorderedList_ProducesDashBullets()
    {
        var html = "<ul><li>First</li><li>Second</li></ul>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("- First", result);
        Assert.Contains("- Second", result);
    }

    [Fact]
    public void Convert_OrderedList_ProducesNumberedItems()
    {
        var html = "<ol><li>First</li><li>Second</li></ol>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("1. First", result);
        Assert.Contains("2. Second", result);
    }

    [Fact]
    public void Convert_EmptyList_ProducesNoOutput()
    {
        var html = "<ul></ul>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Empty(result);
    }

    [Fact]
    public void Convert_ListWithEmptyItems_SkipsEmptyItems()
    {
        var html = "<ul><li>First</li><li></li><li>Second</li></ul>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("- First", result);
        Assert.Contains("- Second", result);
        // Should not have double dashes for empty item
        var dashCount = result.Split("- ").Length - 1;
        Assert.Equal(2, dashCount);
    }

    #endregion

    #region Blockquote Tests

    [Fact]
    public void Convert_Blockquote_PrependsGtSymbol()
    {
        var html = "<blockquote>Quoted text</blockquote>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("> Quoted text", result);
    }

    [Fact]
    public void Convert_EmptyBlockquote_ProducesNoOutput()
    {
        var html = "<blockquote></blockquote>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Empty(result);
    }

    [Fact]
    public void Convert_MultilineBlockquote_QuotesEachLine()
    {
        var html = "<blockquote>Line 1<br>Line 2</blockquote>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("> Line 1", result);
        Assert.Contains("> Line 2", result);
    }

    #endregion

    #region Code Tests

    [Fact]
    public void Convert_PreformattedBlock_UseCodeFence()
    {
        var html = "<pre>code block\nline 2</pre>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("```", result);
        Assert.Contains("code block", result);
    }

    [Fact]
    public void Convert_InlineCode_UsesBackticks()
    {
        var html = "<p>Use <code>function()</code> here.</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("`function()`", result);
    }

    [Fact]
    public void Convert_CodeInsidePre_DoesNotDoubleEscape()
    {
        var html = "<pre><code>function() {\n  return true;\n}</code></pre>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("function()", result);
        // Should not have multiple nested backticks
        var backtickLines = result.Split('\n').Where(l => l.Contains("`function")).ToList();
        Assert.Empty(backtickLines);
    }

    [Fact]
    public void Convert_EmptyCode_ProducesNoOutput()
    {
        var html = "<p>Use <code></code> here.</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.DoesNotContain("``", result);
    }

    #endregion

    #region Horizontal Rule Tests

    [Fact]
    public void Convert_HR_ProducesDashLine()
    {
        var html = "<hr>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("---", result);
    }

    #endregion

    #region Table Tests

    [Fact]
    public void Convert_SimpleTable_ProducesMarkdownTable()
    {
        var html = "<table><tr><th>Header1</th><th>Header2</th></tr><tr><td>Data1</td><td>Data2</td></tr></table>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("| Header1 | Header2 |", result);
        Assert.Contains("| Data1 | Data2 |", result);
    }

    [Fact]
    public void Convert_TableWithPipeInContent_EscapesPipes()
    {
        var html = "<table><tr><th>Col</th></tr><tr><td>a|b</td></tr></table>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains(@"a\|b", result);
    }

    #endregion

    #region Escaping Tests

    [Fact]
    public void Convert_TextWithMarkdownSpecialChars_EscapesThemInPlainText()
    {
        var html = "<p>Use * and _ carefully with # and [link].</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        // Special characters should be escaped when they're plain text
        Assert.Contains(@"\*", result);
        Assert.Contains(@"\_", result);
        Assert.Contains(@"\#", result);
    }

    [Fact]
    public void Convert_BackslashInText_IsEscaped()
    {
        var html = "<p>Path: C:\\folder\\file</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains(@"\\", result);
    }

    #endregion

    #region Container Tests

    [Fact]
    public void Convert_DivWithContent_PassesThroughContent()
    {
        var html = "<div><p>Content</p></div>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("Content", result);
    }

    [Fact]
    public void Convert_ArticleWithContent_PassesThroughContent()
    {
        var html = "<article><p>Article content</p></article>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("Article content", result);
    }

    [Fact]
    public void Convert_SectionWithContent_PassesThroughContent()
    {
        var html = "<section><p>Section content</p></section>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Contains("Section content", result);
    }

    #endregion

    #region Complex Document Tests

    [Fact]
    public void Convert_ComplexDocument_PreservesStructure()
    {
        var html = @"
            <h1>Title</h1>
            <p>Introduction paragraph.</p>
            <h2>Section</h2>
            <p>Some <strong>bold</strong> and <em>italic</em> text.</p>
            <ul>
                <li>Item 1</li>
                <li>Item 2</li>
            </ul>
            <blockquote>A quote</blockquote>
        ";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);

        Assert.Contains("# Title", result);
        Assert.Contains("Introduction paragraph", result);
        Assert.Contains("## Section", result);
        Assert.Contains("**bold**", result);
        Assert.Contains("*italic*", result);
        Assert.Contains("- Item 1", result);
        Assert.Contains("> A quote", result);
    }

    [Fact]
    public void Convert_DocumentWithMixedContent_ProducesConsistentOutput()
    {
        var html = @"
            <div>
                <h1>Heading</h1>
                <p>Paragraph with <a href=""/page"">link</a>.</p>
                <img src=""/image.jpg"" alt=""Alt text"">
                <hr>
                <p>More content.</p>
            </div>
        ";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);

        Assert.Contains("# Heading", result);
        Assert.Contains("[link](/page)", result);
        Assert.Contains("![Alt text](/image.jpg)", result);
        Assert.Contains("---", result);
        Assert.Contains("More content", result);
    }

    #endregion

    #region Whitespace and Cleanup Tests

    [Fact]
    public void Convert_RemovesTrailingWhitespaceFromLines()
    {
        var html = "<p>Text with trailing spaces   </p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        var lines = result.Split('\n');
        foreach (var line in lines)
        {
            if (line.Length > 0)
            {
                Assert.False(char.IsWhiteSpace(line[^1]));
            }
        }
    }

    [Fact]
    public void Convert_TrimsLeadingAndTrailingWhitespace()
    {
        var html = "<p>Content</p>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.False(result.StartsWith(" ") || result.StartsWith("\n"));
        Assert.False(result.EndsWith(" ") || result.EndsWith("\n"));
    }

    #endregion

    #region Empty Document Tests

    [Fact]
    public void Convert_EmptyDocument_ProducesEmptyString()
    {
        var html = "";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Empty(result);
    }

    [Fact]
    public void Convert_DocumentWithOnlyWhitespace_ProducesEmpty()
    {
        var html = "   \n\n   ";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        Assert.Empty(result);
    }

    #endregion
}
