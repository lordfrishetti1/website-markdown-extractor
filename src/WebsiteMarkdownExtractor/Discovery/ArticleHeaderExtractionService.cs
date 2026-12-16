using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class ArticleHeaderExtractionResult
{
    public string? Title { get; init; }
    public IElement? TitleElement { get; init; }
    public string? TitleElementPath { get; init; }
    public string? Author { get; init; }
    public string? PublicationDateText { get; init; }
    public string? Category { get; init; }
    public IReadOnlyList<IElement> MetadataElements { get; init; } = Array.Empty<IElement>();
    public IReadOnlyList<string> MetadataElementPaths { get; init; } = Array.Empty<string>();
}

public sealed class ArticleHeaderExtractionService
{
    private static readonly Regex DatePattern = new(
        @"(?:(?:Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday)\s*,?\s*)?" +
        @"(?:January|February|March|April|May|June|July|August|September|October|November|December)\s+" +
        @"\d{1,2},?\s+\d{4}(?:\s+(?:at\s+)?\d{1,2}:\d{2}\s*(?:AM|PM)?)?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex BylineInCategoryPattern = new(
        @"^(?<author>[\p{Lu}][\p{L}'’.-]*(?:\s+(?:[\p{Lu}][\p{L}'’.-]*|de|del|van|von|da|di)){1,4})" +
        @"\s+in\s+" +
        @"(?<category>[\p{Lu}][\p{L}\p{N}&'’.-]*(?:\s+[\p{Lu}][\p{L}\p{N}&'’.-]*){0,4})$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ExplicitBylinePattern = new(
        @"\b(?:by|author)\s*[:\-]?\s*(?<author>[\p{L}][\p{L}'’.-]*(?:\s+[\p{L}][\p{L}'’.-]*){0,4})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ExplicitCategoryPattern = new(
        @"\b(?:category|section)\s*[:\-]\s*(?<category>[^|,;]+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public ArticleHeaderExtractionResult Extract(IDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var body = document.Body ?? document.DocumentElement as IElement;
        if (body is null)
        {
            return new ArticleHeaderExtractionResult();
        }

        foreach (var candidate in body.QuerySelectorAll("h1,h2,h3,[style],font,b,strong"))
        {
            if (!IsTitleCandidate(candidate))
            {
                continue;
            }

            var title = CleanText(candidate.TextContent);
            if (title is null || title.Length > 140 || title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < 2)
            {
                continue;
            }

            var metadataNodes = new List<IElement>();
            var metadataTexts = new List<string>();
            ParsedMetadata? parsedMetadata = null;
            var next = candidate.NextElementSibling;
            for (var index = 0; next is not null && index < 3; index++, next = next.NextElementSibling)
            {
                if (IsInsideNonArticleRegion(next))
                {
                    break;
                }

                var text = CleanText(next.TextContent);
                if (text is null || text.Length > 260 || !CouldContainHeaderMetadata(text))
                {
                    break;
                }

                metadataNodes.Add(next);
                metadataTexts.Add(text);
                parsedMetadata = ParseMetadata(string.Join(" ", metadataTexts));
                if (parsedMetadata.Date is not null)
                {
                    return new ArticleHeaderExtractionResult
                    {
                        Title = title,
                        TitleElement = candidate,
                        TitleElementPath = GetElementPath(candidate),
                        Author = parsedMetadata.Author,
                        PublicationDateText = parsedMetadata.Date,
                        Category = parsedMetadata.Category,
                        MetadataElements = metadataNodes.AsReadOnly(),
                        MetadataElementPaths = metadataNodes.Select(GetElementPath).ToArray()
                    };
                }
            }

            if (parsedMetadata?.Author is not null)
            {
                return new ArticleHeaderExtractionResult
                {
                    Title = title,
                    TitleElement = candidate,
                    TitleElementPath = GetElementPath(candidate),
                    Author = parsedMetadata.Author,
                    PublicationDateText = parsedMetadata.Date,
                    Category = parsedMetadata.Category,
                    MetadataElements = metadataNodes.AsReadOnly(),
                    MetadataElementPaths = metadataNodes.Select(GetElementPath).ToArray()
                };
            }
        }

        return new ArticleHeaderExtractionResult();
    }

    private static bool IsTitleCandidate(IElement element)
    {
        var tag = element.LocalName;
        if (tag is "h1" or "h2" or "h3")
        {
            return true;
        }

        if (element.QuerySelector("div,article,section,p,ul,ol,table,blockquote") is not null)
        {
            return false;
        }

        var style = element.GetAttribute("style") ?? "";
        var fontSize = Regex.Match(
            style,
            @"font-size\s*:\s*(?<size>\d+(?:\.\d+)?)\s*(?<unit>px|pt)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (fontSize.Success &&
            double.TryParse(
                fontSize.Groups["size"].Value,
                System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture,
                out var size))
        {
            var unit = fontSize.Groups["unit"].Value;
            return unit.Equals("px", StringComparison.OrdinalIgnoreCase)
                ? size >= 20
                : size >= 15;
        }

        return tag == "font" &&
               int.TryParse(element.GetAttribute("size"), out var legacySize) &&
               legacySize >= 5;
    }

    private static bool IsInsideNonArticleRegion(IElement element) =>
        element.Closest("nav,footer,aside") is not null;

    private static bool CouldContainHeaderMetadata(string text) =>
        DatePattern.IsMatch(text) ||
        Regex.IsMatch(text, @"\b(?:by|author|category|section)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
        BylineInCategoryPattern.IsMatch(text);

    private static ParsedMetadata ParseMetadata(string text)
    {
        var dateMatch = DatePattern.Match(text);
        var date = dateMatch.Success ? CleanText(dateMatch.Value) : null;
        var remainder = dateMatch.Success
            ? text.Remove(dateMatch.Index, dateMatch.Length)
            : text;
        remainder = Regex.Replace(remainder, @"[\r\n|•·]+", " ", RegexOptions.CultureInvariant);
        remainder = Regex.Replace(remainder, @"\s+", " ", RegexOptions.CultureInvariant).Trim(' ', ',', ';', '-', '|');

        string? category = null;
        var categoryMatch = ExplicitCategoryPattern.Match(remainder);
        if (categoryMatch.Success)
        {
            category = CleanText(categoryMatch.Groups["category"].Value);
            remainder = ExplicitCategoryPattern.Replace(remainder, " ");
        }

        string? author = null;
        var explicitByline = ExplicitBylinePattern.Match(remainder);
        if (explicitByline.Success)
        {
            author = CleanText(explicitByline.Groups["author"].Value);
        }
        else
        {
            var bylineInCategory = BylineInCategoryPattern.Match(remainder);
            if (bylineInCategory.Success)
            {
                author = CleanText(bylineInCategory.Groups["author"].Value);
                category ??= CleanText(bylineInCategory.Groups["category"].Value);
            }
        }

        return new ParsedMetadata(date, author, category);
    }

    private static string? CleanText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return Regex.Replace(value, @"\s+", " ", RegexOptions.CultureInvariant).Trim();
    }

    private static string GetElementPath(IElement element)
    {
        var segments = new Stack<string>();
        IElement? current = element;
        while (current is not null)
        {
            var sameTagSiblings = current.ParentElement?.Children
                .Where(sibling => sibling.LocalName.Equals(current.LocalName, StringComparison.Ordinal))
                .ToArray() ?? new[] { current };
            var index = Array.FindIndex(sameTagSiblings, sibling => ReferenceEquals(sibling, current)) + 1;
            segments.Push($"{current.LocalName}:nth-of-type({index})");
            current = current.ParentElement;
        }

        return string.Join(" > ", segments);
    }

    private sealed record ParsedMetadata(string? Date, string? Author, string? Category);
}
