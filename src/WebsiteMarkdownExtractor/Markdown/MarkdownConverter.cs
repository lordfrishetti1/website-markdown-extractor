using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using System.Text;
using System.Text.RegularExpressions;

namespace WebsiteMarkdownExtractor.Markdown;

/// <summary>
/// Converts cleaned HTML documents to Markdown while preserving meaningful content and structure.
/// </summary>
public sealed class MarkdownConverter
{
    private const string CodeFenceMarker = "```";
    private static readonly Regex MultipleBlankLinesRegex = new(@"\n\s*\n\s*\n+", RegexOptions.Compiled);
    private static readonly Regex TrailingWhitespaceRegex = new(@"[ \t]+$", RegexOptions.Multiline | RegexOptions.Compiled);

    private readonly TableAnalyzer _tableAnalyzer = new();
    private readonly List<TableRetentionInfo> _retainedTables = new();

    /// <summary>
    /// Gets information about tables that were retained as HTML due to complexity.
    /// </summary>
    public IReadOnlyList<TableRetentionInfo> RetainedTables => _retainedTables.AsReadOnly();

    /// <summary>
    /// Converts a cleaned HTML document to Markdown.
    /// </summary>
    /// <param name="document">The cleaned HTML document to convert.</param>
    /// <returns>The converted Markdown string.</returns>
    public string Convert(IHtmlDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        // Reset retained tables list for new conversion
        _retainedTables.Clear();

        var body = document.Body;
        if (body is null)
        {
            return string.Empty;
        }

        var markdown = ConvertNode(body);
        markdown = CleanupMarkdown(markdown);
        return markdown;
    }

    /// <summary>
    /// Recursively converts an HTML node to Markdown.
    /// </summary>
    private string ConvertNode(INode node)
    {
        if (node.NodeType == NodeType.Text)
        {
            var text = ((IText)node).Data ?? string.Empty;
            return EscapeMarkdown(text);
        }

        if (node.NodeType != NodeType.Element)
        {
            return string.Empty;
        }

        var element = (IElement)node;
        var tagName = element.TagName.ToUpperInvariant();

        return tagName switch
        {
            "H1" => ConvertHeading(element, 1),
            "H2" => ConvertHeading(element, 2),
            "H3" => ConvertHeading(element, 3),
            "H4" => ConvertHeading(element, 4),
            "H5" => ConvertHeading(element, 5),
            "H6" => ConvertHeading(element, 6),
            "P" => ConvertParagraph(element),
            "BR" => "\n",
            "HR" => "\n---\n",
            "BLOCKQUOTE" => ConvertBlockquote(element),
            "UL" => ConvertUnorderedList(element),
            "OL" => ConvertOrderedList(element),
            "LI" => ConvertListItem(element),
            "PRE" => ConvertPreformatted(element),
            "CODE" => ConvertCode(element),
            "STRONG" or "B" => ConvertStrong(element),
            "EM" or "I" => ConvertEmphasis(element),
            "A" => ConvertLink(element),
            "IMG" => ConvertImage(element),
            "TABLE" => ConvertTable(element),
            "ARTICLE" or "SECTION" or "MAIN" or "DIV" => ConvertContainer(element),
            _ => ConvertChildren(element),
        };
    }

    private string ConvertHeading(IElement element, int level)
    {
        var content = ConvertChildren(element).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        var hashes = new string('#', level);
        return $"\n{hashes} {content}\n";
    }

    private string ConvertParagraph(IElement element)
    {
        var content = ConvertChildren(element).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        return $"\n{content}\n";
    }

    private string ConvertBlockquote(IElement element)
    {
        var content = ConvertChildren(element).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        var lines = content.Split('\n');
        var quoted = string.Join("\n", lines.Select(line => $"> {line}"));
        return $"\n{quoted}\n";
    }

    private string ConvertUnorderedList(IElement element)
    {
        var items = element.QuerySelectorAll("li");
        if (items.Length == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder("\n");
        foreach (var item in items)
        {
            var content = ConvertChildren(item as IElement ?? element).Trim();
            if (!string.IsNullOrWhiteSpace(content))
            {
                // Handle multiline list item content
                var lines = content.Split('\n');
                sb.AppendLine($"- {lines[0]}");
                for (int i = 1; i < lines.Length; i++)
                {
                    sb.AppendLine($"  {lines[i]}");
                }
            }
        }
        sb.AppendLine();
        return sb.ToString();
    }

    private string ConvertOrderedList(IElement element)
    {
        var items = element.QuerySelectorAll("li");
        if (items.Length == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder("\n");
        int index = 1;
        foreach (var item in items)
        {
            var content = ConvertChildren(item as IElement ?? element).Trim();
            if (!string.IsNullOrWhiteSpace(content))
            {
                // Handle multiline list item content
                var lines = content.Split('\n');
                sb.AppendLine($"{index}. {lines[0]}");
                for (int i = 1; i < lines.Length; i++)
                {
                    sb.AppendLine($"   {lines[i]}");
                }
                index++;
            }
        }
        sb.AppendLine();
        return sb.ToString();
    }

    private string ConvertListItem(IElement element)
    {
        return ConvertChildren(element);
    }

    private string ConvertPreformatted(IElement element)
    {
        var content = element.TextContent ?? string.Empty;
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        return $"\n{CodeFenceMarker}\n{content}\n{CodeFenceMarker}\n";
    }

    private string ConvertCode(IElement element)
    {
        var parent = element.Parent;
        var isInsidePre = IsAncestorTag(element, "pre");

        if (isInsidePre)
        {
            // Don't wrap in backticks; it's already in a code block
            return ConvertChildren(element);
        }

        var content = ConvertChildren(element).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        return $"`{content}`";
    }

    private string ConvertStrong(IElement element)
    {
        var content = ConvertChildren(element).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        return $"**{content}**";
    }

    private string ConvertEmphasis(IElement element)
    {
        var content = ConvertChildren(element).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        return $"*{content}*";
    }

    private string ConvertLink(IElement element)
    {
        var href = element.GetAttribute("href")?.Trim();
        var text = ConvertChildren(element).Trim();

        // Skip empty links or links without text
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        // Skip links without href
        if (string.IsNullOrWhiteSpace(href))
        {
            return text;
        }

        // Preserve the original href as-is (relative or absolute)
        return $"[{text}]({href})";
    }

    private string ConvertImage(IElement element)
    {
        var src = element.GetAttribute("src")?.Trim();
        var alt = element.GetAttribute("alt")?.Trim() ?? string.Empty;

        // Skip images without src
        if (string.IsNullOrWhiteSpace(src))
        {
            return string.Empty;
        }

        // Preserve the original source path as-is
        return $"![{alt}]({src})";
    }

    private string ConvertTable(IElement table)
    {
        var rows = table.QuerySelectorAll("tr");
        if (rows.Length == 0)
        {
            return string.Empty;
        }

        // Analyze the table to determine conversion strategy
        var analysis = _tableAnalyzer.AnalyzeTable(table);

        if (analysis.RequiresHtmlRetention)
        {
            // Record this table for reporting and preserve it as HTML
            var retention = new TableRetentionInfo
            {
                ComplexityFactors = analysis.ComplexityFactors,
                RowCount = rows.Length
            };
            _retainedTables.Add(retention);

            // Return the table as inline HTML to preserve its structure
            return $"\n{table.OuterHtml}\n";
        }

        if (!analysis.IsSimple)
        {
            // Skip tables we can't analyze
            return string.Empty;
        }

        // Convert simple table to Markdown
        var sb = new StringBuilder("\n");

        try
        {
            for (int rowIndex = 0; rowIndex < rows.Length; rowIndex++)
            {
                var row = rows[rowIndex];
                var cells = row.QuerySelectorAll("th, td");

                if (cells.Length == 0)
                {
                    continue;
                }

                // Convert cells
                var cellContents = new List<string>();
                foreach (var cell in cells)
                {
                    var content = ConvertChildren(cell as IElement ?? table).Trim();
                    // Escape pipes in cell content
                    content = content.Replace("|", "\\|");
                    cellContents.Add(content);
                }

                sb.AppendLine("| " + string.Join(" | ", cellContents) + " |");

                // Add header separator after first row if it looks like a header row
                if (rowIndex == 0 && row.QuerySelectorAll("th").Length > 0)
                {
                    var separators = Enumerable.Repeat("---", cellContents.Count);
                    sb.AppendLine("| " + string.Join(" | ", separators) + " |");
                }
            }

            sb.AppendLine();
            return sb.ToString();
        }
        catch
        {
            // If simple table conversion fails, treat as complex and preserve as HTML
            var retention = new TableRetentionInfo
            {
                ComplexityFactors = new[] { "conversion error" },
                RowCount = rows.Length
            };
            _retainedTables.Add(retention);
            return $"\n{table.OuterHtml}\n";
        }
    }

    private string ConvertContainer(IElement element)
    {
        return ConvertChildren(element);
    }

    private string ConvertChildren(IElement element)
    {
        var sb = new StringBuilder();
        foreach (var child in element.ChildNodes)
        {
            sb.Append(ConvertNode(child));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Escapes special Markdown characters in plain text.
    /// </summary>
    private string EscapeMarkdown(string text)
    {
        // Escape Markdown special characters, but be conservative
        // Only escape if not already in a code context
        var escaped = text
            .Replace(@"\", @"\\") // Escape backslashes first
            .Replace("*", @"\*")
            .Replace("_", @"\_")
            .Replace("[", @"\[")
            .Replace("]", @"\]")
            .Replace("`", @"\`")
            .Replace("#", @"\#")
            .Replace("+", @"\+")
            .Replace("-", @"\-")
            .Replace("!", @"\!");

        return escaped;
    }

    /// <summary>
    /// Performs final cleanup on the generated Markdown.
    /// </summary>
    private string CleanupMarkdown(string markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return string.Empty;
        }

        // Remove trailing whitespace from each line
        markdown = TrailingWhitespaceRegex.Replace(markdown, string.Empty);

        // Replace multiple blank lines with double newline
        markdown = MultipleBlankLinesRegex.Replace(markdown, "\n\n");

        // Trim leading and trailing whitespace from entire document
        markdown = markdown.Trim();

        return markdown;
    }

    /// <summary>
    /// Checks if an element has an ancestor with a specific tag name.
    /// </summary>
    private static bool IsAncestorTag(IElement element, string tagName)
    {
        var parent = element.Parent as IElement;
        while (parent != null)
        {
            if (parent.TagName.Equals(tagName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            parent = parent.Parent as IElement;
        }
        return false;
    }
}
