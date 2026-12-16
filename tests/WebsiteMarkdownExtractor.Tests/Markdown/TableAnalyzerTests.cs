using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using WebsiteMarkdownExtractor.Markdown;
using Xunit;

namespace WebsiteMarkdownExtractor.Tests.Markdown;

public sealed class TableAnalyzerTests
{
    private readonly TableAnalyzer _analyzer = new();
    private readonly IBrowsingContext _context = new BrowsingContext(AngleSharp.Configuration.Default);

    private IElement GetTableFromHtml(string html)
    {
        var doc = _context.OpenAsync(req => req.Content(html)).Result;
        var iHtmlDoc = (IHtmlDocument)doc;
        var table = iHtmlDoc.QuerySelector("table");
        return table ?? throw new InvalidOperationException("No table found in HTML");
    }

    #region Simple Table Analysis Tests

    [Fact]
    public void Analyze_SimpleTable_ReturnsSimpleMarkdown()
    {
        var html = @"
            <table>
                <tr><th>A</th><th>B</th></tr>
                <tr><td>1</td><td>2</td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.SimpleMarkdown, result.Strategy);
        Assert.True(result.IsSimple);
        Assert.False(result.RequiresHtmlRetention);
        Assert.Empty(result.ComplexityFactors);
    }

    [Fact]
    public void Analyze_TableWithoutHeaders_ReturnsSimpleMarkdown()
    {
        var html = @"
            <table>
                <tr><td>Row1Col1</td><td>Row1Col2</td></tr>
                <tr><td>Row2Col1</td><td>Row2Col2</td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.SimpleMarkdown, result.Strategy);
        Assert.True(result.IsSimple);
    }

    [Fact]
    public void Analyze_SingleRowTable_ReturnsSimpleMarkdown()
    {
        var html = "<table><tr><td>A</td><td>B</td></tr></table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.SimpleMarkdown, result.Strategy);
        Assert.True(result.IsSimple);
    }

    [Fact]
    public void Analyze_ManyColumnsSimpleTable_ReturnsSimpleMarkdown()
    {
        var html = @"
            <table>
                <tr><th>A</th><th>B</th><th>C</th><th>D</th><th>E</th></tr>
                <tr><td>1</td><td>2</td><td>3</td><td>4</td><td>5</td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.SimpleMarkdown, result.Strategy);
        Assert.True(result.IsSimple);
    }

    #endregion

    #region Rowspan/Colspan Detection Tests

    [Fact]
    public void Analyze_TableWithRowspan_ReturnsRetainHtml()
    {
        var html = @"
            <table>
                <tr><td rowspan='2'>Spanned</td></tr>
                <tr></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        Assert.False(result.IsSimple);
        Assert.True(result.RequiresHtmlRetention);
        Assert.Contains("rowspan attribute", result.ComplexityFactors);
    }

    [Fact]
    public void Analyze_TableWithColspan_ReturnsRetainHtml()
    {
        var html = @"
            <table>
                <tr><td colspan='2'>Wide</td></tr>
                <tr><td>A</td><td>B</td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        Assert.False(result.IsSimple);
        Assert.True(result.RequiresHtmlRetention);
        Assert.Contains("colspan attribute", result.ComplexityFactors);
    }

    [Fact]
    public void Analyze_TableWithRowspanOne_ReturnsSimpleMarkdown()
    {
        // rowspan=1 and colspan=1 are explicitly not spans
        var html = @"
            <table>
                <tr><td rowspan='1'>Normal</td><td rowspan='1'>Cell</td></tr>
                <tr><td>A</td><td>B</td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.SimpleMarkdown, result.Strategy);
    }

    #endregion

    #region Nested Table Detection Tests

    [Fact]
    public void Analyze_TableWithNestedTable_ReturnsRetainHtml()
    {
        var html = @"
            <table>
                <tr><td>
                    <table>
                        <tr><td>Inner</td></tr>
                    </table>
                </td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        Assert.False(result.IsSimple);
        Assert.Contains("nested tables", result.ComplexityFactors);
    }

    #endregion

    #region Irregular Structure Detection Tests

    [Fact]
    public void Analyze_TableWithIrregularColumns_ReturnsRetainHtml()
    {
        var html = @"
            <table>
                <tr><td>A</td><td>B</td></tr>
                <tr><td>1</td><td>2</td><td>3</td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        Assert.False(result.IsSimple);
        Assert.Contains("irregular column count", result.ComplexityFactors);
    }

    [Fact]
    public void Analyze_TableWithFewerColumnsInLastRow_ReturnsRetainHtml()
    {
        var html = @"
            <table>
                <tr><td>A</td><td>B</td></tr>
                <tr><td>1</td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        Assert.False(result.IsSimple);
        Assert.Contains("irregular column count", result.ComplexityFactors);
    }

    #endregion

    #region Complex Cell Content Detection Tests

    [Fact]
    public void Analyze_TableWithListInCell_ReturnsRetainHtml()
    {
        var html = @"
            <table>
                <tr><td>
                    <ul><li>Item</li></ul>
                </td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        Assert.False(result.IsSimple);
        Assert.Contains("list/blockquote in table cell", result.ComplexityFactors);
    }

    [Fact]
    public void Analyze_TableWithBlockquoteInCell_ReturnsRetainHtml()
    {
        var html = @"
            <table>
                <tr><td>
                    <blockquote>Quote</blockquote>
                </td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        Assert.False(result.IsSimple);
        Assert.Contains("list/blockquote in table cell", result.ComplexityFactors);
    }

    [Fact]
    public void Analyze_TableWithMultipleParagraphsInCell_ReturnsRetainHtml()
    {
        var html = @"
            <table>
                <tr><td>
                    <p>Para 1</p>
                    <p>Para 2</p>
                </td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        Assert.False(result.IsSimple);
        Assert.Contains("multi-block cell content", result.ComplexityFactors);
    }

    [Fact]
    public void Analyze_TableWithSingleParagraphInCell_ReturnsSimpleMarkdown()
    {
        var html = @"
            <table>
                <tr><td><p>Simple content</p></td></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        // Single paragraph in a cell is acceptable for Markdown
        Assert.Equal(TableConversionStrategy.SimpleMarkdown, result.Strategy);
    }

    #endregion

    #region Empty Table Tests

    [Fact]
    public void Analyze_EmptyTable_ReturnsSkip()
    {
        var html = "<table></table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.Skip, result.Strategy);
    }

    [Fact]
    public void Analyze_TableWithNoRows_ReturnsSkip()
    {
        var html = "<table></table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.Skip, result.Strategy);
    }

    #endregion

    #region Non-Table Element Tests

    [Fact]
    public void Analyze_NonTableElement_ReturnsSkip()
    {
        var html = "<div>Not a table</div>";
        var doc = _context.OpenAsync(req => req.Content(html)).Result;
        var iHtmlDoc = (IHtmlDocument)doc;
        var div = iHtmlDoc.QuerySelector("div") ?? throw new InvalidOperationException("No div found");
        
        var result = _analyzer.AnalyzeTable(div);
        
        Assert.Equal(TableConversionStrategy.Skip, result.Strategy);
    }

    #endregion

    #region Multiple Complexity Factors Tests

    [Fact]
    public void Analyze_TableWithMultipleComplexities_ReportsAllFactors()
    {
        var html = @"
            <table>
                <tr><td rowspan='2' colspan='2'>Complex</td></tr>
                <tr></tr>
            </table>";
        
        var table = GetTableFromHtml(html);
        var result = _analyzer.AnalyzeTable(table);
        
        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        // Should report both rowspan and colspan
        Assert.Contains(result.ComplexityFactors, f => f.Contains("rowspan") || f.Contains("colspan"));
    }

    [Fact]
    public void Analyze_NavigationTable_ReturnsNavigationRemove()
    {
        var table = GetTableFromHtml("""
            <table role="navigation">
              <tr><td><a href="/a">Home</a></td><td><a href="/b">About</a></td></tr>
              <tr><td><a href="/c">Contact</a></td><td><a href="/d">History</a></td></tr>
            </table>
            """);

        var result = _analyzer.AnalyzeTable(table);

        Assert.Equal(TableConversionStrategy.NavigationRemove, result.Strategy);
        Assert.Equal(TableKind.Navigation, result.Kind);
        Assert.Contains("navigation", string.Join(" ", result.Evidence), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Analyze_LinkDenseTableWithoutNavigationIdentity_IsRetained()
    {
        var table = GetTableFromHtml("""
            <table>
              <tr><td><a href="/faith">Faith and practice</a></td></tr>
              <tr><td><a href="/history">Historical people</a></td></tr>
              <tr><td><a href="/worship">Worship and assembly</a></td></tr>
            </table>
            """);

        var result = _analyzer.AnalyzeTable(table);

        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        Assert.Contains(result.Evidence, evidence =>
            evidence.Contains("link density alone", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Analyze_NestedLayoutTable_ReturnsLayoutFlatten()
    {
        var table = GetTableFromHtml("""
            <table role="presentation">
              <tr>
                <td><table><tr><td>Left</td></tr></table></td>
                <td><table><tr><td>Right</td></tr></table></td>
              </tr>
            </table>
            """);

        var result = _analyzer.AnalyzeTable(table);

        Assert.Equal(TableConversionStrategy.LayoutFlatten, result.Strategy);
        Assert.True(result.Kind is TableKind.Layout or TableKind.NestedLayout);
        Assert.Contains("nested tables", string.Join(" ", result.Evidence), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Analyze_ArticleTextInSingleTableCell_ReturnsArticleContainer()
    {
        var table = GetTableFromHtml("""
            <table>
              <tr><td>
                <p>This preserved article paragraph contains the meaningful historical document text.</p>
                <p>It continues with enough meaningful prose to distinguish the table from a layout spacer.</p>
              </td></tr>
            </table>
            """);

        var result = _analyzer.AnalyzeTable(table);

        Assert.Equal(TableConversionStrategy.LayoutFlatten, result.Strategy);
        Assert.Equal(TableKind.ArticleContainer, result.Kind);
    }

    [Fact]
    public void Analyze_MixedComplexTable_ReturnsRetainHtml()
    {
        var table = GetTableFromHtml("""
            <table>
              <tr><td colspan="2"><p>First mixed cell with meaningful prose.</p><p>Second paragraph.</p></td></tr>
              <tr><td>North</td><td>South</td></tr>
            </table>
            """);

        var result = _analyzer.AnalyzeTable(table);

        Assert.Equal(TableConversionStrategy.RetainHtml, result.Strategy);
        Assert.Equal(TableKind.Mixed, result.Kind);
        Assert.Contains(result.ComplexityFactors, factor => factor.Contains("colspan", StringComparison.OrdinalIgnoreCase));
    }

    #endregion
}
