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

    [Fact]
    public void Convert_LocalFoundImage_PreservesReferenceAndCaption()
    {
        var root = Path.Combine(Path.GetTempPath(), "WME-Image-" + Guid.NewGuid().ToString("N"));
        var pageDirectory = Directory.CreateDirectory(Path.Combine(root, "pages")).FullName;
        Directory.CreateDirectory(Path.Combine(root, "images"));
        File.WriteAllBytes(Path.Combine(root, "images", "church.jpg"), new byte[] { 1, 2, 3 });
        var pagePath = Path.Combine(pageDirectory, "article.html");

        try
        {
            var doc = ParseHtml("""
                <figure>
                  <img src="../images/church.jpg" alt="Historic church">
                  <figcaption>The historic church building.</figcaption>
                </figure>
                """);
            var converter = new MarkdownConverter();
            var result = converter.Convert(doc, new AssetResolutionContext
            {
                SourceRoot = root,
                SourceHtmlPath = pagePath
            }, "preserve");

            Assert.Contains("../images/church.jpg", result);
            Assert.Contains("Historic church", result);
            Assert.Contains("The historic church building.", result);
            Assert.Contains(converter.AssetReferences, evidence =>
                evidence.Status == AssetReferenceStatus.LocalFound);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData("preserve", "missing.jpg")]
    [InlineData("placeholder", "[Missing image: Missing church]")]
    [InlineData("omit", "")]
    public void Convert_MissingLocalImage_AppliesConfiguredPolicy(
        string policy,
        string expected)
    {
        var root = Path.Combine(Path.GetTempPath(), "WME-Missing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var pagePath = Path.Combine(root, "article.html");

        try
        {
            var doc = ParseHtml("""<img src="missing.jpg" alt="Missing church">""");
            var converter = new MarkdownConverter();
            var result = converter.Convert(doc, new AssetResolutionContext
            {
                SourceRoot = root,
                SourceHtmlPath = pagePath
            }, policy);

            if (policy == "omit")
            {
                Assert.Empty(result);
            }
            else
            {
                Assert.Contains(expected, result);
            }
            Assert.Contains(converter.AssetReferences, evidence =>
                evidence.Status == AssetReferenceStatus.LocalMissing &&
                evidence.OriginalReference == "missing.jpg");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void Convert_RemoteAndTrackingImages_ReportsWithoutDownloading()
    {
        var root = Path.Combine(Path.GetTempPath(), "WME-Remote-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var doc = ParseHtml("""
                <img src="https://example.org/photo.jpg" alt="Remote photo">
                <img src="/tracking/pixel.gif" width="1" height="1" alt="">
                """);
            var converter = new MarkdownConverter();
            var result = converter.Convert(doc, new AssetResolutionContext
            {
                SourceRoot = root,
                SourceHtmlPath = Path.Combine(root, "article.html")
            }, "preserve");

            Assert.Contains("https://example.org/photo.jpg", result);
            Assert.DoesNotContain("tracking/pixel.gif", result);
            Assert.Contains(converter.AssetReferences, evidence =>
                evidence.Status == AssetReferenceStatus.RemoteReference);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void Convert_RemovesCorroboratedNavigationImageLinksButPreservesContentImageLinks()
    {
        var root = Path.Combine(Path.GetTempPath(), "WME-ImageLinks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllBytes(Path.Combine(root, "home.gif"), new byte[] { 1 });
        File.WriteAllBytes(Path.Combine(root, "map.jpg"), new byte[] { 2 });

        try
        {
            var doc = ParseHtml("""
                <nav><a href="index.html"><img src="home.gif" alt="Home"></a></nav>
                <article><a href="full-map.html"><img src="map.jpg" alt="Historic map"></a></article>
                """);
            var converter = new MarkdownConverter();
            var result = converter.Convert(doc, new AssetResolutionContext
            {
                SourceRoot = root,
                SourceHtmlPath = Path.Combine(root, "article.html")
            }, "preserve");

            Assert.DoesNotContain("home.gif", result);
            Assert.Contains("full-map.html", result);
            Assert.Contains("Historic map", result);
            Assert.Contains(converter.AssetReferences, item =>
                item.OriginalReference == "home.gif" && item.IsNavigationLinked);
            Assert.Contains(converter.AssetReferences, item =>
                item.OriginalReference == "map.jpg" && !item.IsNavigationLinked);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Convert_NavigationTable_RemovesTableBoilerplate()
    {
        var doc = ParseHtml("""
            <body>
              <table role="navigation">
                <tr><td><a href="/home">Home</a></td><td><a href="/about">About</a></td></tr>
                <tr><td><a href="/contact">Contact</a></td><td><a href="/history">History</a></td></tr>
              </table>
              <p>The sermon remains meaningful.</p>
            </body>
            """);

        var result = _converter.Convert(doc);

        Assert.DoesNotContain("Home", result);
        Assert.DoesNotContain("/home", result);
        Assert.Contains("The sermon remains meaningful.", result);
        Assert.Contains(_converter.TableConversions, table =>
            table.Action == "remove-navigation" && table.Kind == TableKind.Navigation);
    }

    [Fact]
    public void Convert_LinkDenseTableWithoutNavigationIdentity_PreservesIndexLinks()
    {
        var doc = ParseHtml("""
            <table>
              <tr><td><a href="/faith">Faith and practice</a></td></tr>
              <tr><td><a href="/history">Historical people</a></td></tr>
              <tr><td><a href="/worship">Worship and assembly</a></td></tr>
            </table>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("Faith and practice", result);
        Assert.Contains("Historical people", result);
        Assert.Contains("Worship and assembly", result);
        Assert.Contains(_converter.TableConversions, table =>
            table.Action == "retain-html" &&
            table.Evidence.Any(evidence => evidence.Contains("link density alone", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Convert_VerseTableKeepsCellAssociationAndInlineStructure()
    {
        var doc = ParseHtml("""
            <table>
              <tr><td><h4>1</h4></td><td>The first verse.<br>Its continuation.
                Wrapped source line.</td></tr>
              <tr><td><h4>2</h4></td><td>The second verse.</td></tr>
            </table>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("| 1 | The first verse.<br>Its continuation. Wrapped source line. |", result);
        Assert.Contains("| 2 | The second verse. |", result);
        Assert.DoesNotContain("####", result);
    }

    [Fact]
    public void Convert_NestedLayoutTableDoesNotDuplicateCellsAndReportsOwnRows()
    {
        var converter = new MarkdownConverter();
        var doc = ParseHtml("""
            <table role="presentation">
              <tr>
                <td>Before the nested layout</td>
                <td>
                  <table role="presentation">
                    <tr><td>Nested section</td><td><img src="/images/diagram.png" alt="Historical diagram"></td></tr>
                  </table>
                </td>
                <td>After the nested layout</td>
              </tr>
            </table>
            """);

        var result = converter.Convert(doc);

        Assert.Contains("Before the nested layout", result);
        Assert.Contains("Nested section", result);
        Assert.Contains("![Historical diagram](/images/diagram.png)", result);
        Assert.Contains("After the nested layout", result);
        Assert.Equal(1, result.Split("Nested section", StringSplitOptions.None).Length - 1);
        Assert.Equal(1, converter.TableConversions[0].RowCount);
    }

    [Fact]
    public void Convert_QuestionnaireLayoutTableRetainsQuestionAndChoiceText()
    {
        var doc = ParseHtml("""
            <table role="presentation">
              <tr><td><strong>Question 1</strong></td><td>What does the name Jesus mean?</td></tr>
              <tr><td><label><input type="radio" name="q1"> Jehovah is Salvation</label></td><td><label><input type="radio" name="q1"> A place name</label></td></tr>
            </table>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("Question 1", result);
        Assert.Contains("What does the name Jesus mean?", result);
        Assert.Contains("Jehovah is Salvation", result);
        Assert.Contains("A place name", result);
    }

    [Fact]
    public void Convert_ArticleTableContainer_PreservesArticleText()
    {
        var doc = ParseHtml("""
            <table>
              <tr><td>
                <p>This historical article remains inside a layout table and must not be discarded.</p>
                <p>Its second paragraph is also meaningful document text.</p>
              </td></tr>
            </table>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("historical article remains inside", result);
        Assert.Contains("second paragraph", result);
        Assert.Contains(_converter.TableConversions, table =>
            table.Action == "flatten-layout" && table.Kind == TableKind.ArticleContainer);
    }

    [Fact]
    public void Convert_MixedComplexTable_RetainsSafeHtmlAndText()
    {
        var doc = ParseHtml("""
            <table>
              <tr><td colspan="2">
                <p>Meaningful text</p>
                <script>alert('unsafe')</script>
              </td></tr>
              <tr><td>Left source value</td><td>Right source value</td></tr>
            </table>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("Meaningful text", result);
        Assert.Contains("<td colspan=\"2\">", result);
        Assert.True(result.IndexOf("Left source value", StringComparison.Ordinal) <
                    result.IndexOf("Right source value", StringComparison.Ordinal));
        Assert.DoesNotContain("<script", result);
        Assert.DoesNotContain("alert(", result);
        Assert.Contains(_converter.RetainedTables, table =>
            table.Kind == TableKind.Mixed && table.ComplexityFactors.Count > 0);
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

    [Fact]
    public void Convert_NestedOutlines_PreservesNesting()
    {
        var doc = ParseHtml("""
            <ol>
              <li>First
                <ul><li>Nested one</li><li>Nested two</li></ul>
              </li>
              <li>Second</li>
            </ol>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("1. First", result);
        Assert.Contains("Nested one", result);
        Assert.Contains("Nested two", result);
        Assert.Contains("2. Second", result);
    }

    [Fact]
    public void Convert_DescriptionList_PreservesTermsAndDescriptions()
    {
        var doc = ParseHtml("""
            <dl>
              <dt>Faith</dt><dd>Confidence in historical belief.</dd>
              <dt>Grace</dt><dd>Divine favor.</dd>
            </dl>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("**Faith**", result);
        Assert.Contains(": Confidence in historical belief.", result);
        Assert.Contains("**Grace**", result);
        Assert.Contains(": Divine favor.", result);
    }

    [Fact]
    public void Convert_HistoricalInlineTags_PreservesTextAndSubstructure()
    {
        var doc = ParseHtml("""
            <p><font face="serif">Historical text</font>
            <center>Centered hymn line</center>
            H<sub>2</sub>O and 10<sup>th</sup> Psalm.</p>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("Historical text", result);
        Assert.Contains("Centered hymn line", result);
        Assert.Contains("<sub>2</sub>", result);
        Assert.Contains("<sup>th</sup>", result);
    }

    [Fact]
    public void Convert_BrBasedHymn_PreservesLineBreaks()
    {
        var doc = ParseHtml("""
            <blockquote>
              Lead me gently,<br>
              Along the way.<br>
              Keep my steps steady.
            </blockquote>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("> Lead me gently,", result);
        Assert.Contains("> Along the way.", result);
        Assert.Contains("> Keep my steps steady.", result);
    }

    [Fact]
    public void Convert_HistoricalPresentationHeadings_UsesContextWithoutPromotingCenteredProse()
    {
        var doc = ParseHtml("""
            <center>
              <b><font size="+2">SERMON TITLE</font></b>
              <p><b>Subtitle</b></p>
            </center>
            <p>Introduction remains ordinary prose.</p>
            <p><font size="5">I. The First Section:</font></p>
            <center><b>This is a complete centered sentence.</b></center>
            <center><b><a href="/archive">Archive index</a></b></center>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("# SERMON TITLE", result);
        Assert.Contains("## **Subtitle**", result);
        Assert.Contains("## I. The First Section:", result);
        Assert.Contains("This is a complete centered sentence.", result);
        Assert.DoesNotContain("# **This is a complete centered sentence.", result);
        Assert.DoesNotContain("# Archive index", result);
        Assert.Equal(3, result.Split('\n').Count(line => line.StartsWith('#')));
    }

    [Fact]
    public void Convert_LegacyPreformattedOutline_PreservesOutlineAndDoesNotInventQuotesOrCode()
    {
        var doc = ParseHtml("""
            <blockquote>
              <blockquote>
                <pre><b>"THE FIRST EPISTLE"</b>
            <b><u>INTRODUCTION</u></b>
            1. First point continues
               on the next source line
               a. Nested first point
               b. Nested second point
            2. Second point</pre>
              </blockquote>
            </blockquote>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("INTRODUCTION", result);
        Assert.Contains("1. First point continues", result);
        Assert.Contains("on the next source line", result);
        Assert.Contains("   - a. Nested first point", result);
        Assert.Contains("   - b. Nested second point", result);
        Assert.Contains("2. Second point", result);
        Assert.DoesNotContain("> ", result);
        Assert.DoesNotContain("```", result);
    }

    [Fact]
    public void Convert_InlineFormatting_PreservesWhitespaceAtEmphasisAndLinkBoundaries()
    {
        var doc = ParseHtml("""
            <p>He <b>kept </b>doing good, and <a href="/page">the word </a>continues.</p>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("He **kept** doing good, and [the word](/page) continues.", result);
    }

    [Fact]
    public void Convert_HorizontalRuleBetweenParagraphs_RemainsAThematicBreak()
    {
        var doc = ParseHtml("<p>First paragraph.</p><hr><p>Second paragraph.</p>");

        var result = _converter.Convert(doc);

        Assert.Contains("---", result);
        Assert.True(result.IndexOf("First paragraph.", StringComparison.Ordinal) <
                    result.IndexOf("---", StringComparison.Ordinal));
        Assert.True(result.IndexOf("---", StringComparison.Ordinal) <
                    result.IndexOf("Second paragraph.", StringComparison.Ordinal));
    }

    [Fact]
    public void Convert_DoesNotPreserveJavascriptLinks()
    {
        var doc = ParseHtml("""
            <p>
              <a href="javascript:alert('x')">Unsafe text</a>
              <a href=" java&#x0A;script:alert('x')">Obfuscated text</a>
              <a href="/safe">Safe text</a>
            </p>
            """);

        var result = _converter.Convert(doc);

        Assert.Contains("Unsafe text", result);
        Assert.Contains("Obfuscated text", result);
        Assert.Contains("[Safe text](/safe)", result);
        Assert.DoesNotContain("javascript:", result);
        Assert.DoesNotContain("script:", result);
    }

    #endregion
}
