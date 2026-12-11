using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using WebsiteMarkdownExtractor.Markdown;
using Xunit;

namespace WebsiteMarkdownExtractor.Tests.Markdown;

public sealed class TableHandlingTests
{
    private readonly MarkdownConverter _converter = new();
    private readonly IBrowsingContext _context = new BrowsingContext(AngleSharp.Configuration.Default);

    private IHtmlDocument ParseHtml(string html)
    {
        var doc = _context.OpenAsync(req => req.Content(html)).Result;
        return (IHtmlDocument)doc;
    }

    #region Simple Table Tests

    [Fact]
    public void Convert_SimpleTable_ProducesMarkdownTable()
    {
        var html = @"
            <table>
                <tr><th>Name</th><th>Age</th></tr>
                <tr><td>Alice</td><td>30</td></tr>
                <tr><td>Bob</td><td>25</td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        Assert.Contains("| Name | Age |", result);
        Assert.Contains("| Alice | 30 |", result);
        Assert.Contains("| Bob | 25 |", result);
        Assert.Empty(_converter.RetainedTables);
    }

    [Fact]
    public void Convert_TableWithoutHeaderRow_ProducesMarkdownTable()
    {
        var html = @"
            <table>
                <tr><td>Row1Col1</td><td>Row1Col2</td></tr>
                <tr><td>Row2Col1</td><td>Row2Col2</td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        Assert.Contains("| Row1Col1 | Row1Col2 |", result);
        Assert.Contains("| Row2Col1 | Row2Col2 |", result);
        Assert.Empty(_converter.RetainedTables);
    }

    [Fact]
    public void Convert_SingleColumnTable_ProducesMarkdownTable()
    {
        var html = @"
            <table>
                <tr><th>Item</th></tr>
                <tr><td>First</td></tr>
                <tr><td>Second</td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        Assert.Contains("| Item |", result);
        Assert.Contains("| First |", result);
        Assert.Contains("| Second |", result);
        Assert.Empty(_converter.RetainedTables);
    }

    [Fact]
    public void Convert_TableWithManyColumns_ProducesMarkdownTable()
    {
        var html = @"
            <table>
                <tr><th>A</th><th>B</th><th>C</th><th>D</th><th>E</th></tr>
                <tr><td>1</td><td>2</td><td>3</td><td>4</td><td>5</td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        Assert.Contains("| A | B | C | D | E |", result);
        Assert.Contains("| 1 | 2 | 3 | 4 | 5 |", result);
        Assert.Empty(_converter.RetainedTables);
    }

    #endregion

    #region Complex Table Tests - Rowspan/Colspan

    [Fact]
    public void Convert_TableWithRowspan_RetainsAsHtml()
    {
        var html = @"
            <table>
                <tr><th>A</th><th>B</th></tr>
                <tr><td rowspan='2'>Spanned</td><td>Cell1</td></tr>
                <tr><td>Cell2</td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Complex table should be retained as HTML
        Assert.Contains("<table>", result);
        Assert.Single(_converter.RetainedTables);
        Assert.Contains("rowspan attribute", _converter.RetainedTables[0].ComplexityFactors);
    }

    [Fact]
    public void Convert_TableWithColspan_RetainsAsHtml()
    {
        var html = @"
            <table>
                <tr><th colspan='2'>Header</th></tr>
                <tr><td>Cell1</td><td>Cell2</td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Complex table should be retained as HTML
        Assert.Contains("<table>", result);
        Assert.Single(_converter.RetainedTables);
        Assert.Contains("colspan attribute", _converter.RetainedTables[0].ComplexityFactors);
    }

    #endregion

    #region Nested Table Tests

    [Fact]
    public void Convert_TableWithNestedTable_RetainsAsHtml()
    {
        var html = @"
            <table>
                <tr><th>Outer</th></tr>
                <tr><td>
                    <table>
                        <tr><td>Inner</td></tr>
                    </table>
                </td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Complex table should be retained as HTML
        Assert.Contains("<table>", result);
        Assert.Single(_converter.RetainedTables);
        Assert.Contains("nested tables", _converter.RetainedTables[0].ComplexityFactors);
    }

    #endregion

    #region Irregular Structure Tests

    [Fact]
    public void Convert_TableWithIrregularColumns_RetainsAsHtml()
    {
        var html = @"
            <table>
                <tr><th>A</th><th>B</th></tr>
                <tr><td>Cell1</td><td>Cell2</td><td>Extra</td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Irregular table should be retained as HTML
        Assert.Contains("<table>", result);
        Assert.Single(_converter.RetainedTables);
        Assert.Contains("irregular column count", _converter.RetainedTables[0].ComplexityFactors);
    }

    #endregion

    #region Complex Cell Content Tests

    [Fact]
    public void Convert_TableWithListInCell_RetainsAsHtml()
    {
        var html = @"
            <table>
                <tr><th>Items</th></tr>
                <tr><td>
                    <ul>
                        <li>Item 1</li>
                        <li>Item 2</li>
                    </ul>
                </td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Complex table should be retained as HTML
        Assert.Contains("<table>", result);
        Assert.Single(_converter.RetainedTables);
        Assert.Contains("list/blockquote in table cell", _converter.RetainedTables[0].ComplexityFactors);
    }

    [Fact]
    public void Convert_TableWithMultipleParagraphsInCell_RetainsAsHtml()
    {
        var html = @"
            <table>
                <tr><th>Content</th></tr>
                <tr><td>
                    <p>Paragraph 1</p>
                    <p>Paragraph 2</p>
                </td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Complex table should be retained as HTML
        Assert.Contains("<table>", result);
        Assert.Single(_converter.RetainedTables);
        Assert.Contains("multi-block cell content", _converter.RetainedTables[0].ComplexityFactors);
    }

    [Fact]
    public void Convert_TableWithBlockquoteInCell_RetainsAsHtml()
    {
        var html = @"
            <table>
                <tr><th>Quotes</th></tr>
                <tr><td>
                    <blockquote>A quote</blockquote>
                </td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Complex table should be retained as HTML
        Assert.Contains("<table>", result);
        Assert.Single(_converter.RetainedTables);
        Assert.Contains("list/blockquote in table cell", _converter.RetainedTables[0].ComplexityFactors);
    }

    #endregion

    #region Empty Table Tests

    [Fact]
    public void Convert_EmptyTable_ProducesNoOutput()
    {
        var html = "<table></table>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        Assert.Empty(result);
        Assert.Empty(_converter.RetainedTables);
    }

    [Fact]
    public void Convert_TableWithNoRows_ProducesNoOutput()
    {
        var html = "<table><tbody></tbody></table>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        Assert.Empty(result);
        Assert.Empty(_converter.RetainedTables);
    }

    #endregion

    #region Pipe Escaping Tests

    [Fact]
    public void Convert_TableCellWithPipes_EscapesPipes()
    {
        var html = @"
            <table>
                <tr><th>A | B</th></tr>
                <tr><td>a|b</td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Pipes in cell content should be escaped
        Assert.Contains(@"A \| B", result);
        Assert.Contains(@"a\|b", result);
        Assert.Empty(_converter.RetainedTables);
    }

    #endregion

    #region Data Preservation Tests

    [Fact]
    public void Convert_ComplexTablePreservesAllContent()
    {
        var html = @"
            <table>
                <tr><th>Header</th></tr>
                <tr><td>Important <strong>data</strong></td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // All content should be preserved, either in Markdown or as retained HTML
        Assert.True(
            result.Contains("Important") ||
            result.Contains("<table>"),
            "Table content should be preserved"
        );
    }

    [Fact]
    public void Convert_MultipleComplexTables_TracksAllRetentions()
    {
        var html = @"
            <div>
                <table>
                    <tr><td rowspan='2'>Spanned</td></tr>
                    <tr></tr>
                </table>
                <table>
                    <tr><td colspan='2'>Wide</td></tr>
                </table>
            </div>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Both complex tables should be tracked
        Assert.Equal(2, _converter.RetainedTables.Count);
    }

    #endregion

    #region HTML Preservation Tests

    [Fact]
    public void Convert_RetainedTableContainsValidHtml()
    {
        var html = @"
            <table>
                <tr><td rowspan='2'>Cell</td></tr>
                <tr></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // The result should contain HTML table markup
        Assert.Contains("<table>", result);
        Assert.Contains("<td", result);
        Assert.Contains("</table>", result);
    }

    [Fact]
    public void Convert_RetainedTableReportsComplexityFactors()
    {
        var html = @"
            <table>
                <tr><td rowspan='2'>A</td><td colspan='2'>B</td></tr>
                <tr><td>C</td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Retention info should include the complexity factors
        Assert.Single(_converter.RetainedTables);
        var retention = _converter.RetainedTables[0];
        Assert.NotEmpty(retention.ComplexityFactors);
        Assert.Contains(
            retention.ComplexityFactors,
            f => f.Contains("rowspan") || f.Contains("colspan") || f.Contains("irregular")
        );
    }

    #endregion

    #region Edge Case Tests

    [Fact]
    public void Convert_SingleCellTable_ProducesMarkdownTable()
    {
        var html = "<table><tr><td>Only cell</td></tr></table>";
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        Assert.Contains("| Only cell |", result);
        Assert.Empty(_converter.RetainedTables);
    }

    [Fact]
    public void Convert_TableWithEmptyCells_ProducesMarkdownTable()
    {
        var html = @"
            <table>
                <tr><th>A</th><th>B</th></tr>
                <tr><td>Filled</td><td></td></tr>
                <tr><td></td><td>Filled</td></tr>
            </table>";
        
        var doc = ParseHtml(html);
        var result = _converter.Convert(doc);
        
        // Empty cells should still produce a table
        Assert.Contains("| Filled |  |", result);
        Assert.Empty(_converter.RetainedTables);
    }

    #endregion
}
