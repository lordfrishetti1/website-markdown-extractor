using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using System.Text;
using System.Text.RegularExpressions;
using WebsiteMarkdownExtractor.Discovery;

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
    Skip,

    /// <summary>Layout table whose text is to be flattened into document structure.</summary>
    LayoutFlatten,

    /// <summary>Navigation table that is confirmed website boilerplate.</summary>
    NavigationRemove
}

public enum TableKind
{
    Unrecognized,
    GenuineData,
    Layout,
    Navigation,
    NestedLayout,
    ArticleContainer,
    Mixed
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
    public TableKind Kind { get; init; } = TableKind.Unrecognized;
    public double Confidence { get; init; }
    public IReadOnlyList<string> Evidence { get; init; } = Array.Empty<string>();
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
            return new TableAnalysisResult
            {
                Strategy = TableConversionStrategy.Skip,
                Confidence = 1,
                Evidence = new[] { "element is not TABLE" }
            };
        }

        var rows = GetRowsForTable(table);
        if (rows.Length == 0)
        {
            return new TableAnalysisResult
            {
                Strategy = TableConversionStrategy.Skip,
                Kind = TableKind.Unrecognized,
                Evidence = new[] { "table contains no rows" }
            };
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

        var evidence = new List<string>();
        var directCells = rows.SelectMany(GetDirectCellsForRow).ToArray();

        var text = HtmlTextUtilities.NormalizeWhitespace(table.TextContent ?? string.Empty);
        var linkTextLength = table.QuerySelectorAll("a")
            .Sum(link => HtmlTextUtilities.NormalizeWhitespace(link.TextContent).Length);
        var linkDensity = text.Length == 0 ? 0 : Math.Min(1, linkTextLength / (double)text.Length);
        var linkCount = table.QuerySelectorAll("a").Length;
        var headerCount = directCells.Count(cell =>
            cell.TagName.Equals("TH", StringComparison.OrdinalIgnoreCase));
        var nestedTableCount = table.QuerySelectorAll("table").Where(nested => !ReferenceEquals(nested, table)).Count();
        var paragraphCount = table.QuerySelectorAll("p").Length;
        var repeatedColumns = HasRepeatedColumnPattern(rows);

        var identity = string.Join(" ",
            table.Id,
            table.ClassName,
            table.GetAttribute("role"),
            table.GetAttribute("data-purpose"),
            table.GetAttribute("summary"));
        var navigationIdentity = ContainsNavigationIdentity(identity);
        var role = table.GetAttribute("role") ?? string.Empty;
        var roleNavigation = role.Equals("navigation", StringComparison.OrdinalIgnoreCase) ||
                             role.Equals("menu", StringComparison.OrdinalIgnoreCase);
        var layoutIdentity = ContainsLayoutIdentity(identity);
        var rolePresentation = role.Equals("presentation", StringComparison.OrdinalIgnoreCase) ||
                               role.Equals("layout", StringComparison.OrdinalIgnoreCase);

        var navigation = roleNavigation || navigationIdentity;
        if (navigation)
        {
            evidence.Add("explicit navigation role or identity");
            if (roleNavigation) evidence.Add($"role={role}");
            if (navigationIdentity) evidence.Add("navigation-related id/class/token");
            return new TableAnalysisResult
            {
                Strategy = TableConversionStrategy.NavigationRemove,
                Kind = TableKind.Navigation,
                Confidence = roleNavigation || navigationIdentity ? 0.95 : 0.82,
                ComplexityFactors = complexityFactors,
                Evidence = evidence
            };
        }

        if (linkCount >= 3 && linkDensity >= 0.80 &&
            headerCount == 0 && !repeatedColumns)
        {
            evidence.Add("high link density alone does not confirm navigation; table retained");
            return new TableAnalysisResult
            {
                Strategy = TableConversionStrategy.RetainHtml,
                Kind = TableKind.Unrecognized,
                ComplexityFactors = complexityFactors
                    .Append("ambiguous navigation intent")
                    .ToArray(),
                Evidence = evidence
            };
        }

        var directRowText = directCells
            .Select(cell => HtmlTextUtilities.NormalizeWhitespace(cell.TextContent))
            .Where(value => value.Length > 0)
            .ToArray();
        var substantialArticleText = text.Length >= 120 &&
                                     paragraphCount >= 1 &&
                                     linkDensity < 0.50;
        var singleContentCell = directCells.Length == 1 &&
                                table.QuerySelectorAll("table").Length == 0;

        if (substantialArticleText && singleContentCell)
        {
            evidence.Add("substantial article text in a single table cell");
            evidence.Add("low link density");
            return new TableAnalysisResult
            {
                Strategy = TableConversionStrategy.LayoutFlatten,
                Kind = TableKind.ArticleContainer,
                Confidence = 0.88,
                ComplexityFactors = complexityFactors,
                Evidence = evidence
            };
        }

        var layout = rolePresentation || layoutIdentity;
        if (layout)
        {
            evidence.Add("layout-related role/identity or nested layout structure");
            if (nestedTableCount > 0) evidence.Add("nested tables");
            return new TableAnalysisResult
            {
                Strategy = TableConversionStrategy.LayoutFlatten,
                Kind = nestedTableCount > 0 ? TableKind.NestedLayout : TableKind.Layout,
                Confidence = rolePresentation || layoutIdentity ? 0.92 : 0.78,
                ComplexityFactors = complexityFactors,
                Evidence = evidence
            };
        }

        var genuineData = headerCount > 0 ||
                          repeatedColumns && headerCount == 0 && directCells.Length >= 4 &&
                          linkDensity < 0.50;
        if (genuineData && !hasSpans && !hasNestedTables && !isIrregular && !hasComplexContent)
        {
            evidence.Add(headerCount > 0 ? "header cells identify tabular data" : "regular repeated column pattern");
            return new TableAnalysisResult
            {
                Strategy = TableConversionStrategy.SimpleMarkdown,
                Kind = TableKind.GenuineData,
                Confidence = headerCount > 0 ? 0.96 : 0.82,
                ComplexityFactors = complexityFactors,
                Evidence = evidence
            };
        }

        if (hasSpans || hasNestedTables || isIrregular || hasComplexContent)
        {
            evidence.Add("complex structure may not be represented faithfully by Markdown tables");
            if (hasSpans) evidence.Add("rowspan or colspan");
            if (hasNestedTables) evidence.Add("nested tables");
            if (isIrregular) evidence.Add("irregular row/column structure");
            if (hasComplexContent) evidence.Add("complex cell content");
            return new TableAnalysisResult
            {
                Strategy = TableConversionStrategy.RetainHtml,
                Kind = (paragraphCount > 0 || directRowText.Any(value => value.Length >= 120))
                    ? TableKind.Mixed
                    : TableKind.Unrecognized,
                Confidence = 0.86,
                ComplexityFactors = complexityFactors,
                Evidence = evidence
            };
        }

        evidence.Add("regular table structure with no unhandled complexity");
        return new TableAnalysisResult
        {
            Strategy = TableConversionStrategy.SimpleMarkdown,
            Kind = TableKind.GenuineData,
            Confidence = 0.70,
            Evidence = evidence
        };
    }

    internal static IElement[] GetRowsForTable(IElement table) =>
        table.QuerySelectorAll("tr")
            .Where(row => ReferenceEquals(row.Closest("table"), table))
            .ToArray();

    internal static IElement[] GetDirectCellsForRow(IElement row) =>
        row.Children
            .Where(cell =>
                cell.TagName.Equals("TH", StringComparison.OrdinalIgnoreCase) ||
                cell.TagName.Equals("TD", StringComparison.OrdinalIgnoreCase))
            .ToArray();

    /// <summary>
    /// Checks if any cells in the table have rowspan or colspan attributes.
    /// </summary>
    private bool HasRowOrColSpans(IReadOnlyList<IElement> rows, List<string> factors)
    {
        foreach (var row in rows)
        {
            var cells = GetDirectCellsForRow(row);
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
    private bool CheckIrregularStructure(IReadOnlyList<IElement> rows, List<string> factors)
    {
        int? expectedColumns = null;

        foreach (var row in rows)
        {
            var cells = GetDirectCellsForRow(row);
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
    private bool HasComplexCellContent(IReadOnlyList<IElement> rows, List<string> factors)
    {
        foreach (var row in rows)
        {
            var cells = GetDirectCellsForRow(row);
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

    private static bool HasRepeatedColumnPattern(IReadOnlyList<IElement> rows)
    {
        var counts = rows
            .Select(row => GetDirectCellsForRow(row).Length)
            .Where(count => count > 0)
            .ToArray();
        return counts.Length >= 2 &&
               counts.Distinct().Count() == 1 &&
               counts[0] >= 2;
    }

    private static bool ContainsNavigationIdentity(string identity)
    {
        var tokenSource = Regex.Replace(
            identity,
            @"([a-z0-9])([A-Z])",
            "$1 $2",
            RegexOptions.CultureInvariant);
        var identityTokens = Regex.Matches(tokenSource, @"[A-Za-z0-9]+")
            .Cast<Match>()
            .Select(match => match.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var navigationTokens = new[]
        {
            "nav", "navigation", "menu", "breadcrumb", "breadcrumbs",
            "pagination", "pager", "sidebar", "toplinks", "subnav", "sitenav"
        };
        var compoundTokens = new[] { "toplinks", "subnav", "sitenav" };
        return navigationTokens.Any(identityTokens.Contains) ||
               compoundTokens.Any(token =>
                   identity.Contains(token, StringComparison.OrdinalIgnoreCase));
    }

    private static bool ContainsLayoutIdentity(string identity)
    {
        var tokens = new[]
        {
            "layout", "page-layout", "container", "columns", "two-col",
            "three-col", "outertable", "spacer", "frame"
        };
        return tokens.Any(token =>
            identity.Contains(token, StringComparison.OrdinalIgnoreCase));
    }
}
