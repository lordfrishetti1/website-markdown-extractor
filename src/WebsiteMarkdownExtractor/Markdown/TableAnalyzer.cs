using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using System.Text;
using System.Text.RegularExpressions;

namespace WebsiteMarkdownExtractor.Markdown;

/// <summary>
/// Determines how a table should be handled during Markdown conversion.
/// </summary>
public enum TableConversionStrategy
{
    /// <summary>Simple table that can be safely converted to Markdown table format.</summary>
    SimpleMarkdown,
    
    /// <summary>Complex table that requires HTML preservation (rowspan, colspan, nested tables).</summary>
    RetainHtml,
    
    /// <summary>Table with no content or unrecognized structure.</summary>
    Skip
}

/// <summary>
/// Result of analyzing a table for conversion possibility.
/// </summary>
public sealed class TableAnalysisResult
{
    /// <summary>Gets the recommended conversion strategy.</summary>
    public TableConversionStrategy Strategy { get; init; }
    
    /// <summary>Gets whether the table is simple enough for Markdown conversion.</summary>
    public bool IsSimple => Strategy == TableConversionStrategy.SimpleMarkdown;
    
    /// <summary>Gets whether the table has complex features requiring HTML retention.</summary>
    public bool RequiresHtmlRetention => Strategy == TableConversionStrategy.RetainHtml;
    
    /// <summary>Gets complexity factors that prevent simple Markdown conversion.</summary>
    public IReadOnlyList<string> ComplexityFactors { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Analyzes and handles table conversion for Markdown, preserving complex tables as HTML.
/// </summary>
public sealed class TableAnalyzer
{
    /// <summary>
    /// Analyzes a table element to determine the appropriate conversion strategy.
    /// </summary>
    /// <param name="table">The table element to analyze.</param>
    /// <returns>Analysis result with recommended strategy.</returns>
    public TableAnalysisResult AnalyzeTable(IElement table)
    {
        ArgumentNullException.ThrowIfNull(table);

        if (table.TagName.ToUpperInvariant() != "TABLE")
        {
            return new TableAnalysisResult { Strategy = TableConversionStrategy.Skip };
        }

        var rows = table.QuerySelectorAll("tr");
        if (rows.Length == 0)
        {
            return new TableAnalysisResult { Strategy = TableConversionStrategy.Skip };
        }

        var complexityFactors = new List<string>();

        // Check for rowspan/colspan
        bool hasSpans = HasRowOrColSpans(rows, complexityFactors);

        // Check for nested tables
        bool hasNestedTables = HasNestedTables(table, complexityFactors);

        // Check for irregular structure (varying column counts)
        bool isIrregular = CheckIrregularStructure(rows, complexityFactors);

        // Check for cells with multiple paragraphs or complex content
        bool hasComplexContent = HasComplexCellContent(rows, complexityFactors);

        // Determine strategy
        if (hasSpans || hasNestedTables || isIrregular || hasComplexContent)
        {
            return new TableAnalysisResult
            {
                Strategy = TableConversionStrategy.RetainHtml,
                ComplexityFactors = complexityFactors
            };
        }

        return new TableAnalysisResult { Strategy = TableConversionStrategy.SimpleMarkdown };
    }

    /// <summary>
    /// Checks if any cells in the table have rowspan or colspan attributes.
    /// </summary>
    private bool HasRowOrColSpans(IHtmlCollection<IElement> rows, List<string> factors)
    {
        foreach (var row in rows)
        {
            var cells = row.QuerySelectorAll("th, td");
            foreach (var cell in cells)
            {
                var rowspan = cell.GetAttribute("rowspan");
                var colspan = cell.GetAttribute("colspan");

                if (!string.IsNullOrEmpty(rowspan) && rowspan != "1")
                {
                    factors.Add("rowspan attribute");
                    return true;
                }

                if (!string.IsNullOrEmpty(colspan) && colspan != "1")
                {
                    factors.Add("colspan attribute");
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Checks if the table contains nested tables.
    /// </summary>
    private bool HasNestedTables(IElement table, List<string> factors)
    {
        var nestedTables = table.QuerySelectorAll("table");
        // If there are any nested tables, length > 0
        if (nestedTables.Length > 0)
        {
            factors.Add("nested tables");
            return true;
        }

        return false;
    }

    /// <summary>
    /// Checks if rows have an irregular number of columns.
    /// </summary>
    private bool CheckIrregularStructure(IHtmlCollection<IElement> rows, List<string> factors)
    {
        int? expectedColumns = null;

        foreach (var row in rows)
        {
            var cells = row.QuerySelectorAll("th, td");
            int columnCount = cells.Length;

            if (expectedColumns is null)
            {
                expectedColumns = columnCount;
            }
            else if (columnCount != expectedColumns)
            {
                factors.Add("irregular column count");
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks if cells contain complex content (multiple paragraphs, lists, etc.).
    /// </summary>
    private bool HasComplexCellContent(IHtmlCollection<IElement> rows, List<string> factors)
    {
        foreach (var row in rows)
        {
            var cells = row.QuerySelectorAll("th, td");
            foreach (var cell in cells)
            {
                // Check for multiple block-level elements
                var blockElements = cell.QuerySelectorAll("p, div, ul, ol, blockquote, pre, table");
                if (blockElements.Length > 1)
                {
                    factors.Add("multi-block cell content");
                    return true;
                }

                // Check for lists or blockquotes
                var lists = cell.QuerySelectorAll("ul, ol, blockquote, pre");
                if (lists.Length > 0)
                {
                    factors.Add("list/blockquote in table cell");
                    return true;
                }
            }
        }

        return false;
    }
}
