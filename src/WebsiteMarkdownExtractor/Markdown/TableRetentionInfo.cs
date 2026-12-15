namespace WebsiteMarkdownExtractor.Markdown;

/// <summary>
/// Information about a table that was retained as HTML rather than converted to Markdown.
/// </summary>
public sealed class TableRetentionInfo
{
    /// <summary>
    /// Gets the factors that prevented simple Markdown conversion.
    /// </summary>
    public IReadOnlyList<string> ComplexityFactors { get; init; } = Array.Empty<string>();
    
    /// <summary>
    /// Gets the number of rows in the retained table.
    /// </summary>
    public int RowCount { get; init; }
    public TableKind Kind { get; init; } = TableKind.Unrecognized;
    public double Confidence { get; init; }
    public IReadOnlyList<string> Evidence { get; init; } = Array.Empty<string>();
    public string Action { get; init; } = "retain-html";
}
