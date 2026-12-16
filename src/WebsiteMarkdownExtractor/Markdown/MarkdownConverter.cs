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
    private readonly List<TableRetentionInfo> _tableConversions = new();
    private readonly List<AssetReferenceEvidence> _assetReferences = new();
    private AssetResolutionContext? _assetContext;
    private string _missingImageAction = "preserve";
    private bool _preserveImages = true;
    private int _tableCellDepth;
    private int _suppressHistoricalHeadingDetection;

    /// <summary>
    /// Gets information about tables that were retained as HTML due to complexity.
    /// </summary>
    public IReadOnlyList<TableRetentionInfo> RetainedTables => _retainedTables.AsReadOnly();
    public IReadOnlyList<TableRetentionInfo> TableConversions => _tableConversions.AsReadOnly();
    public IReadOnlyList<AssetReferenceEvidence> AssetReferences => _assetReferences.AsReadOnly();

    /// <summary>
    /// Converts a cleaned HTML document to Markdown.
    /// </summary>
    /// <param name="document">The cleaned HTML document to convert.</param>
    /// <returns>The converted Markdown string.</returns>
    public string Convert(IHtmlDocument document)
    {
        return Convert(document, null, "preserve", preserveImages: true);
    }

    public string Convert(
        IHtmlDocument document,
        AssetResolutionContext? assetContext,
        string missingImageAction,
        bool preserveImages = true)
    {
        ArgumentNullException.ThrowIfNull(document);

        // Reset retained tables list for new conversion
        _retainedTables.Clear();
        _tableConversions.Clear();
        _assetReferences.Clear();
        _tableCellDepth = 0;
        _suppressHistoricalHeadingDetection = 0;
        _assetContext = assetContext;
        _missingImageAction = string.IsNullOrWhiteSpace(missingImageAction)
            ? "preserve"
            : missingImageAction.ToLowerInvariant();
        _preserveImages = preserveImages;
        if (assetContext is not null)
        {
            foreach (var evidence in new AssetReferenceResolver().Resolve(document, assetContext))
            {
                _assetReferences.Add(evidence);
            }
        }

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
            if (_tableCellDepth > 0 &&
                (node.Parent as IElement)?.Closest("pre, code") is null)
            {
                text = Regex.Replace(text, @"\s+", " ");
            }
            return EscapeMarkdown(text);
        }

        if (node.NodeType != NodeType.Element)
        {
            return string.Empty;
        }

        var element = (IElement)node;
        var tagName = element.TagName.ToUpperInvariant();
        if (_suppressHistoricalHeadingDetection == 0 &&
            HistoricalStructureHeuristics.TryGetPresentationHeadingLevel(element, out var headingLevel))
        {
            return ConvertHistoricalHeading(element, headingLevel);
        }

        return tagName switch
        {
            "H1" => ConvertHeading(element, 1),
            "H2" => ConvertHeading(element, 2),
            "H3" => ConvertHeading(element, 3),
            "H4" => ConvertHeading(element, 4),
            "H5" => ConvertHeading(element, 5),
            "H6" => ConvertHeading(element, 6),
            "P" => ConvertParagraph(element),
            "BR" => _tableCellDepth > 0 ? "<br>" : "\n",
            "HR" => "\n---\n",
            "BLOCKQUOTE" => ConvertBlockquote(element),
            "UL" => ConvertUnorderedList(element),
            "OL" => ConvertOrderedList(element),
            "LI" => ConvertListItem(element),
            "PRE" => ConvertPreformatted(element),
            "CODE" => ConvertCode(element),
            "STRONG" or "B" => ConvertStrong(element),
            "EM" or "I" => ConvertEmphasis(element),
            "SUP" => ConvertSuperscript(element),
            "SUB" => ConvertSubscript(element),
            "A" => ConvertLink(element),
            "IMG" => ConvertImage(element),
            "TABLE" => ConvertTable(element),
            "DL" => ConvertDescriptionList(element),
            "DT" or "DD" => ConvertDescriptionItem(element),
            "FONT" or "CENTER" or "SPAN" or "NOBR" or "WBR" => ConvertContainer(element),
            "ARTICLE" or "SECTION" or "MAIN" or "DIV" => ConvertContainer(element),
            _ => ConvertChildren(element),
        };
    }

    private string ConvertHeading(IElement element, int level)
    {
        var content = ConvertChildrenWithoutHistoricalHeading(element).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        if (_tableCellDepth > 0)
        {
            return content;
        }

        var hashes = new string('#', level);
        return $"\n{hashes} {content}\n";
    }

    private string ConvertHistoricalHeading(IElement element, int level)
    {
        var content = ConvertChildrenWithoutHistoricalHeading(element).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        var hashes = new string('#', level);
        return $"\n{hashes} {content}\n";
    }

    private string ConvertChildrenWithoutHistoricalHeading(IElement element)
    {
        _suppressHistoricalHeadingDetection++;
        try
        {
            return ConvertChildren(element);
        }
        finally
        {
            _suppressHistoricalHeadingDetection--;
        }
    }

    private string ConvertParagraph(IElement element)
    {
        var content = ConvertChildren(element).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        if (_tableCellDepth > 0)
        {
            return content;
        }

        return $"\n{NormalizeLegacyOutline(content)}\n";
    }

    private string ConvertBlockquote(IElement element)
    {
        if (HistoricalStructureHeuristics.IsLegacyOutlineIndentationBlockquote(element))
        {
            return ConvertChildren(element);
        }

        var content = ConvertChildren(element).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        var lines = content
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToArray();
        if (lines.Length == 0)
        {
            return string.Empty;
        }
        var quoted = string.Join("\n", lines.Select(line => $"> {line}"));
        return $"\n{quoted}\n";
    }

    private string ConvertUnorderedList(IElement element)
    {
        var items = element.Children
            .Where(child => child.TagName.Equals("LI", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (items.Length == 0)
        {
            return ConvertChildren(element);
        }

        var sb = new StringBuilder("\n");
        foreach (var item in items)
        {
            var content = ConvertListItemContent(item, 0).Trim();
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
        var items = element.Children
            .Where(child => child.TagName.Equals("LI", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (items.Length == 0)
        {
            return ConvertChildren(element);
        }

        var sb = new StringBuilder("\n");
        int index = 1;
        foreach (var item in items)
        {
            var content = ConvertListItemContent(item, 0).Trim();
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

    private string ConvertListItemContent(IElement item, int depth)
    {
        var sb = new StringBuilder();
        foreach (var child in item.ChildNodes)
        {
            if (child is IElement childElement &&
                childElement.TagName.Equals("UL", StringComparison.OrdinalIgnoreCase))
            {
                sb.Append('\n');
                sb.Append(ConvertNestedUnorderedList(childElement, depth + 1));
            }
            else if (child is IElement childElement2 &&
                     childElement2.TagName.Equals("OL", StringComparison.OrdinalIgnoreCase))
            {
                sb.Append('\n');
                sb.Append(ConvertNestedOrderedList(childElement2, depth + 1));
            }
            else
            {
                sb.Append(ConvertNode(child));
            }
        }
        return sb.ToString();
    }

    private string ConvertNestedUnorderedList(IElement element, int depth)
    {
        var sb = new StringBuilder();
        var indentation = new string(' ', depth * 2);
        foreach (var item in element.Children.Where(child =>
                     child.TagName.Equals("LI", StringComparison.OrdinalIgnoreCase)))
        {
            var content = ConvertListItemContent(item, depth).Trim();
            if (!string.IsNullOrWhiteSpace(content))
            {
                sb.AppendLine($"{indentation}- {content.Replace("\n", "\n" + indentation + "  ", StringComparison.Ordinal)}");
            }
        }
        return sb.ToString();
    }

    private string ConvertNestedOrderedList(IElement element, int depth)
    {
        var sb = new StringBuilder();
        var indentation = new string(' ', depth * 3);
        var index = 1;
        foreach (var item in element.Children.Where(child =>
                     child.TagName.Equals("LI", StringComparison.OrdinalIgnoreCase)))
        {
            var content = ConvertListItemContent(item, depth).Trim();
            if (!string.IsNullOrWhiteSpace(content))
            {
                sb.AppendLine($"{indentation}{index}. {content.Replace("\n", "\n" + indentation + "   ", StringComparison.Ordinal)}");
                index++;
            }
        }
        return sb.ToString();
    }

    private string ConvertDescriptionList(IElement element)
    {
        var sb = new StringBuilder("\n");
        foreach (var child in element.Children)
        {
            if (child.TagName.Equals("DT", StringComparison.OrdinalIgnoreCase))
            {
                var term = ConvertChildren(child).Trim();
                if (term.Length > 0)
                {
                    sb.AppendLine($"**{term}**");
                }
            }
            else if (child.TagName.Equals("DD", StringComparison.OrdinalIgnoreCase))
            {
                var description = ConvertChildren(child).Trim();
                if (description.Length > 0)
                {
                    sb.AppendLine($": {description}");
                }
            }
        }
        sb.AppendLine();
        return sb.ToString();
    }

    private string ConvertDescriptionItem(IElement element)
    {
        var content = ConvertChildren(element).Trim();
        return content.Length == 0 ? string.Empty : content;
    }

    private string ConvertPreformatted(IElement element)
    {
        if (HistoricalStructureHeuristics.IsLegacyOutlinePreformatted(element))
        {
            return $"\n{NormalizeLegacyOutline(ConvertChildren(element))}\n";
        }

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

        var content = ConvertChildren(element);
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        return WrapInlineContent(content, "`", "`");
    }

    private string ConvertStrong(IElement element)
    {
        var content = ConvertChildren(element);
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        return WrapInlineContent(content, "**", "**");
    }

    private string ConvertEmphasis(IElement element)
    {
        var content = ConvertChildren(element);
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        return WrapInlineContent(content, "*", "*");
    }

    private string ConvertSuperscript(IElement element)
    {
        var content = ConvertChildren(element).Trim();
        return string.IsNullOrWhiteSpace(content) ? string.Empty : $"<sup>{content}</sup>";
    }

    private string ConvertSubscript(IElement element)
    {
        var content = ConvertChildren(element).Trim();
        return string.IsNullOrWhiteSpace(content) ? string.Empty : $"<sub>{content}</sub>";
    }

    private string ConvertLink(IElement element)
    {
        var href = element.GetAttribute("href")?.Trim();
        if (IsNavigationImageLink(element, href))
        {
            return string.Empty;
        }

        var text = ConvertChildren(element);
        var trimmedText = text.Trim();

        // Skip empty links or links without text
        if (string.IsNullOrWhiteSpace(trimmedText))
        {
            return string.Empty;
        }

        // Skip links without href
        if (string.IsNullOrWhiteSpace(href))
        {
            return text;
        }

        if (IsUnsafeUrl(href))
        {
            return text;
        }

        // Preserve the original href as-is (relative or absolute)
        return WrapInlineContent(text, "[", $"]({href})");
    }

    private static string WrapInlineContent(string content, string prefix, string suffix)
    {
        var trimmed = content.Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        var leadingWhitespaceLength = content.Length - content.TrimStart().Length;
        var trailingWhitespaceLength = content.Length - content.TrimEnd().Length;
        var trailingWhitespaceStart = content.Length - trailingWhitespaceLength;
        return content[..leadingWhitespaceLength] +
               prefix +
               trimmed +
               suffix +
               content[trailingWhitespaceStart..];
    }

    private static string NormalizeLegacyOutline(string content)
    {
        var lines = content.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
        var markerMatches = lines
            .Select(line => Regex.Match(
                line,
                @"^(?<indent>[ \t\u00a0]*)(?<marker>\d{1,3}[.)]|[A-Za-z][.)])[ \t\u00a0]+(?<text>\S.*)$",
                RegexOptions.CultureInvariant))
            .Where(match => match.Success)
            .ToArray();
        if (markerMatches.Length < 3 ||
            !markerMatches.Any(match => char.IsDigit(match.Groups["marker"].Value[0])) ||
            !markerMatches.Any(match => char.IsLetter(match.Groups["marker"].Value[0])))
        {
            return content;
        }

        var normalized = new List<string>(lines.Length);
        int? activeDepth = null;
        foreach (var line in lines)
        {
            var match = Regex.Match(
                line,
                @"^(?<indent>[ \t\u00a0]*)(?<marker>\d{1,3}[.)]|[A-Za-z][.)])[ \t\u00a0]+(?<text>\S.*)$",
                RegexOptions.CultureInvariant);
            if (match.Success)
            {
                var marker = match.Groups["marker"].Value;
                var text = match.Groups["text"].Value;
                var sourceIndent = match.Groups["indent"].Value.Length;
                var isNumeric = char.IsDigit(marker[0]);
                var depth = isNumeric && sourceIndent < 4
                    ? 0
                    : Math.Clamp(sourceIndent / 4, 1, 3);
                if (!isNumeric && sourceIndent < 4)
                {
                    depth = 1;
                }

                normalized.Add(depth == 0
                    ? $"{marker} {text}"
                    : $"{new string(' ', depth * 3)}- {marker} {text}");
                activeDepth = depth;
                continue;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                normalized.Add(string.Empty);
                continue;
            }

            if (activeDepth is not null && !line.TrimStart().StartsWith('#'))
            {
                normalized.Add($"{new string(' ', (activeDepth.Value + 1) * 3)}{line.TrimStart()}");
                continue;
            }

            activeDepth = null;
            normalized.Add(line);
        }

        return string.Join("\n", normalized);
    }

    private bool IsNavigationImageLink(IElement link, string? href)
    {
        if (string.IsNullOrWhiteSpace(href))
        {
            return false;
        }

        return link.QuerySelectorAll("img").Any(image =>
        {
            var src = image.GetAttribute("src")?.Trim();
            return !string.IsNullOrWhiteSpace(src) &&
                   _assetReferences.Any(reference =>
                       reference.IsNavigationLinked &&
                       string.Equals(reference.OriginalReference, src, StringComparison.OrdinalIgnoreCase) &&
                       string.Equals(reference.LinkTarget, href, StringComparison.Ordinal));
        });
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
        if (IsUnsafeUrl(src))
        {
            return string.Empty;
        }
        if (!_preserveImages)
        {
            return string.Empty;
        }
        var linkTarget = element.Closest("a")?.GetAttribute("href")?.Trim();
        var evidence = _assetReferences.FirstOrDefault(reference =>
            string.Equals(reference.OriginalReference, src, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(reference.AltText, alt, StringComparison.Ordinal) &&
            string.Equals(reference.LinkTarget, linkTarget, StringComparison.Ordinal));
        evidence ??= _assetReferences.FirstOrDefault(reference =>
            string.Equals(reference.OriginalReference, src, StringComparison.OrdinalIgnoreCase));
        if (evidence is not null)
        {
            if (evidence.Status is AssetReferenceStatus.Unsafe or
                AssetReferenceStatus.Decorative)
            {
                return string.Empty;
            }
            if (evidence.Status is AssetReferenceStatus.Malformed)
            {
                return _missingImageAction == "placeholder"
                    ? $"[Missing or malformed image: {DisplayAltText(alt)}]"
                    : _missingImageAction == "omit"
                        ? string.Empty
                        : $"![{alt}]({src})";
            }
            if (evidence.Status == AssetReferenceStatus.LocalMissing)
            {
                return _missingImageAction switch
                {
                    "placeholder" => $"[Missing image: {DisplayAltText(alt)}]",
                    "omit" => string.Empty,
                    _ => $"![{alt}]({src})"
                };
            }
        }

        var caption = GetImageCaption(element);
        var markdown = $"![{alt}]({src})";
        return string.IsNullOrWhiteSpace(caption)
            ? markdown
            : $"{markdown}\n\n*{caption.Trim()}*";
    }

    private static string DisplayAltText(string alt) =>
        string.IsNullOrWhiteSpace(alt) ? "image" : alt.Trim();

    private static string? GetImageCaption(IElement image)
    {
        var figure = image.ParentElement;
        while (figure is not null && !figure.TagName.Equals("FIGURE", StringComparison.OrdinalIgnoreCase))
        {
            figure = figure.ParentElement;
        }
        var figcaption = figure?.QuerySelector("figcaption");
        var text = figcaption?.TextContent;
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private string ConvertTable(IElement table)
    {
        var rows = TableAnalyzer.GetRowsForTable(table);
        if (rows.Length == 0)
        {
            return string.Empty;
        }

        // Analyze the table to determine conversion strategy
        var analysis = _tableAnalyzer.AnalyzeTable(table);

        if (analysis.Strategy == TableConversionStrategy.NavigationRemove)
        {
            var conversion = new TableRetentionInfo
            {
                ComplexityFactors = new[] { "confirmed-navigation-boilerplate" },
                RowCount = rows.Length,
                Kind = analysis.Kind,
                Confidence = analysis.Confidence,
                Evidence = analysis.Evidence,
                Action = "remove-navigation"
            };
            _tableConversions.Add(conversion);
            return string.Empty;
        }

        if (analysis.Strategy == TableConversionStrategy.LayoutFlatten)
        {
            _tableConversions.Add(new TableRetentionInfo
            {
                ComplexityFactors = analysis.ComplexityFactors,
                RowCount = rows.Length,
                Kind = analysis.Kind,
                Confidence = analysis.Confidence,
                Evidence = analysis.Evidence,
                Action = "flatten-layout"
            });
            return $"\n{FlattenTable(table)}\n";
        }

        if (analysis.RequiresHtmlRetention)
        {
            // Record this table for reporting and preserve it as HTML
            var retention = new TableRetentionInfo
            {
                ComplexityFactors = analysis.ComplexityFactors,
                RowCount = rows.Length,
                Kind = analysis.Kind,
                Confidence = analysis.Confidence,
                Evidence = analysis.Evidence
            };
            _retainedTables.Add(retention);
            _tableConversions.Add(retention);

            // Return the table as inline HTML to preserve its structure
            return $"\n{CreateSafeHtmlClone(table)}\n";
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
                var cells = TableAnalyzer.GetDirectCellsForRow(row);

                if (cells.Length == 0)
                {
                    continue;
                }

                // Convert cells
                var cellContents = new List<string>();
                foreach (var cell in cells)
                {
                    var content = ConvertTableCell(cell);
                    // Escape pipes in cell content
                    content = content.Replace("|", "\\|");
                    cellContents.Add(content);
                }

                sb.AppendLine("| " + string.Join(" | ", cellContents) + " |");

                // Add header separator after first row if it looks like a header row
                if (rowIndex == 0 && cells.Any(cell =>
                        cell.TagName.Equals("TH", StringComparison.OrdinalIgnoreCase)))
                {
                    var separators = Enumerable.Repeat("---", cellContents.Count);
                    sb.AppendLine("| " + string.Join(" | ", separators) + " |");
                }
            }

            sb.AppendLine();
            _tableConversions.Add(new TableRetentionInfo
            {
                ComplexityFactors = Array.Empty<string>(),
                RowCount = rows.Length,
                Kind = analysis.Kind,
                Confidence = analysis.Confidence,
                Evidence = analysis.Evidence,
                Action = "markdown-table"
            });
            return sb.ToString();
        }
        catch
        {
            // If simple table conversion fails, treat as complex and preserve as HTML
            var retention = new TableRetentionInfo
            {
                ComplexityFactors = new[] { "conversion error" },
                RowCount = rows.Length,
                Kind = analysis.Kind,
                Confidence = analysis.Confidence,
                Evidence = analysis.Evidence
            };
            _retainedTables.Add(retention);
            _tableConversions.Add(retention);
            return $"\n{CreateSafeHtmlClone(table)}\n";
        }
    }

    private string ConvertContainer(IElement element)
    {
        return ConvertChildren(element);
    }

    private string FlattenTable(IElement table)
    {
        var sb = new StringBuilder();
        foreach (var row in TableAnalyzer.GetRowsForTable(table))
        {
            var cells = TableAnalyzer.GetDirectCellsForRow(row);
            var rowText = new List<string>();
            foreach (var cell in cells)
            {
                var content = ConvertChildren(cell).Trim();
                if (!string.IsNullOrWhiteSpace(content))
                {
                    rowText.Add(content);
                }
            }
            if (rowText.Count > 0)
            {
                sb.AppendLine(string.Join(" | ", rowText));
            }
        }
        if (sb.Length == 0)
        {
            return ConvertChildren(table).Trim();
        }
        return sb.ToString().Trim();
    }

    private string ConvertTableCell(IElement cell)
    {
        _tableCellDepth++;
        try
        {
            return ConvertChildren(cell).Trim();
        }
        finally
        {
            _tableCellDepth--;
        }
    }

    private static string CreateSafeHtmlClone(IElement table)
    {
        if (table.Clone(deep: true) is not IElement clone)
        {
            return string.Empty;
        }
        clone.QuerySelectorAll("script, style, noscript, iframe, frame, object, embed, applet")
            .ToList()
            .ForEach(element => element.Parent?.RemoveChild(element));

        foreach (var element in clone.QuerySelectorAll("*").ToArray())
        {
            foreach (var attribute in element.Attributes.ToArray())
            {
                var name = attribute.Name;
                var value = attribute.Value ?? string.Empty;
                if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("style", StringComparison.OrdinalIgnoreCase) && IsUnsafeStyle(value) ||
                    IsUrlAttribute(name) && IsUnsafeUrl(value))
                {
                    element.RemoveAttribute(name);
                }
            }
        }
        return clone.OuterHtml;
    }

    private static bool IsUrlAttribute(string name)
    {
        return name.Equals("href", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("src", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("action", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("formaction", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("poster", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("cite", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("xlink:href", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("data", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUnsafeStyle(string value)
    {
        var normalized = value.Replace(" ", string.Empty).ToLowerInvariant();
        return normalized.Contains("javascript:", StringComparison.Ordinal) ||
               normalized.Contains("expression(", StringComparison.Ordinal) ||
               normalized.Contains("-moz-binding", StringComparison.Ordinal);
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

    private static bool IsUnsafeUrl(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }
        var normalized = new string(value
            .Where(character => !char.IsControl(character) && !char.IsWhiteSpace(character))
            .ToArray())
            .ToLowerInvariant();
        return normalized.StartsWith("javascript:", StringComparison.Ordinal) ||
               normalized.StartsWith("vbscript:", StringComparison.Ordinal) ||
               normalized.StartsWith("data:text/html", StringComparison.Ordinal) ||
               normalized.StartsWith("data:application/xhtml+xml", StringComparison.Ordinal);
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
