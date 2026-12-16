using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;

namespace WebsiteMarkdownExtractor.Markdown;

internal static class HistoricalStructureHeuristics
{
    private static readonly Regex OutlineMarkerRegex = new(
        @"(?m)^[ \t\u00a0]*(?:\d{1,3}[.)]|[A-Za-z][.)])[ \t\u00a0]+\S",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex RomanHeadingRegex = new(
        @"^[IVXLCDM]{1,6}[.)][ \t]+\S",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static IReadOnlyList<(IElement Element, int Level)> FindPresentationHeadings(
        IHtmlDocument document)
    {
        var result = new List<(IElement Element, int Level)>();
        foreach (var element in document.QuerySelectorAll("p, center, font, b, strong"))
        {
            if (!TryGetPresentationHeadingLevel(element, out var level) ||
                result.Any(candidate => candidate.Element.Contains(element)))
            {
                continue;
            }

            result.Add((element, level));
        }

        return result;
    }

    public static bool TryGetPresentationHeadingLevel(IElement element, out int level)
    {
        level = 0;
        var tag = element.TagName.ToUpperInvariant();
        if (tag is not ("P" or "CENTER" or "FONT" or "B" or "STRONG"))
        {
            return false;
        }

        if (element.Closest("a") is not null || element.QuerySelector("a") is not null)
        {
            return false;
        }

        var text = NormalizeText(element.TextContent);
        if (text.Length is 0 or > 120 ||
            element.QuerySelector("p, div, section, article, ul, ol, table, blockquote, pre") is not null ||
            !IsStandalone(element, tag))
        {
            return false;
        }

        var fontHeadingLevel = GetFontHeadingLevel(element);
        var isCentered = IsCentered(element);
        var isBold = tag is "B" or "STRONG" || element.QuerySelector("b, strong") is not null;
        var isInPre = element.Closest("pre") is not null;
        var isHeadingText = IsUppercase(text) || RomanHeadingRegex.IsMatch(text);

        if (fontHeadingLevel is not null && isHeadingText)
        {
            level = fontHeadingLevel.Value;
            return true;
        }

        if (isInPre && isBold && isHeadingText && !LooksLikeAlphaOutlineItem(text))
        {
            var pre = element.Closest("pre");
            var firstEmphasis = pre?.QuerySelector("b, strong");
            level = firstEmphasis is not null && firstEmphasis.Contains(element)
                ? 1
                : 2;
            return true;
        }

        if (isCentered && isBold &&
            !LooksLikeSentence(text) &&
            (isHeadingText || text.Length <= 70))
        {
            level = RomanHeadingRegex.IsMatch(text) || !IsUppercase(text) ? 2 : 1;
            return true;
        }

        return false;
    }

    public static bool IsLegacyOutlinePreformatted(IElement element)
    {
        var text = element.TextContent ?? string.Empty;
        return text.Length >= 100 &&
               OutlineMarkerRegex.Matches(text).Count >= 3 &&
               element.QuerySelector("b, strong, u") is not null;
    }

    public static bool IsLegacyOutlineIndentationBlockquote(IElement element)
    {
        var preformatted = element.QuerySelector("pre");
        if (preformatted is null || !IsLegacyOutlinePreformatted(preformatted))
        {
            return false;
        }

        return element.QuerySelector("blockquote") is not null ||
               element.ParentElement?.Closest("blockquote") is not null;
    }

    public static int CountLegacyOutlineItems(IHtmlDocument document) =>
        document.QuerySelectorAll("pre, p")
            .Where(element =>
                element.TagName.Equals("PRE", StringComparison.OrdinalIgnoreCase)
                    ? IsLegacyOutlinePreformatted(element)
                    : IsLegacyOutlineParagraph(element))
            .Sum(element => OutlineMarkerRegex.Matches(element.TextContent ?? string.Empty).Count);

    public static bool IsLegacyOutlineParagraph(IElement element)
    {
        var text = element.TextContent ?? string.Empty;
        var markers = OutlineMarkerRegex.Matches(text);
        return markers.Count >= 3 &&
               markers.Cast<Match>().Any(match =>
                   Regex.IsMatch(match.Value, @"[0-9]")) &&
               markers.Cast<Match>().Any(match =>
                   Regex.IsMatch(match.Value, @"[A-Za-z][.)]"));
    }

    private static bool IsStandalone(IElement element, string tag)
    {
        if (tag is "P" or "CENTER")
        {
            return true;
        }

        var parent = element.ParentElement;
        if (parent is null)
        {
            return true;
        }

        if (parent.TagName.Equals("PRE", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (parent.TagName.Equals("CENTER", StringComparison.OrdinalIgnoreCase))
        {
            return parent.ChildNodes
                .OfType<IText>()
                .All(node => string.IsNullOrWhiteSpace(node.Data));
        }

        if (parent.TagName.Equals("P", StringComparison.OrdinalIgnoreCase) ||
            parent.TagName.Equals("FONT", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(
                NormalizeText(parent.TextContent),
                NormalizeText(element.TextContent),
                StringComparison.Ordinal);
        }

        return false;
    }

    private static int? GetFontHeadingLevel(IElement element)
    {
        var levels = new List<int>();
        if (element.TagName.Equals("FONT", StringComparison.OrdinalIgnoreCase))
        {
            AddFontHeadingLevel(element, levels);
        }

        foreach (var font in element.QuerySelectorAll("font[size]"))
        {
            AddFontHeadingLevel(font, levels);
        }

        return levels.Count == 0 ? null : levels.Min();
    }

    private static void AddFontHeadingLevel(IElement font, ICollection<int> levels)
    {
        var value = font.GetAttribute("size")?.Trim();
        if (value is null || !int.TryParse(value.TrimStart('+'), out var size))
        {
            return;
        }

        var level = value.StartsWith("+", StringComparison.Ordinal)
            ? size >= 2 ? 1 : 2
            : size >= 6 ? 1
            : size == 5 ? 2
            : size == 4 ? 3
            : 0;
        if (level > 0)
        {
            levels.Add(level);
        }
    }

    private static bool IsCentered(IElement element)
    {
        for (var current = element; current is not null; current = current.ParentElement)
        {
            if (current.TagName.Equals("CENTER", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    current.GetAttribute("align")?.Trim(),
                    "center",
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsUppercase(string text)
    {
        var letters = text.Where(char.IsLetter).ToArray();
        return letters.Length >= 3 && letters.All(char.IsUpper);
    }

    private static bool LooksLikeSentence(string text) =>
        text.EndsWith(".", StringComparison.Ordinal) ||
        text.EndsWith("?", StringComparison.Ordinal) ||
        text.EndsWith("!", StringComparison.Ordinal);

    private static bool LooksLikeAlphaOutlineItem(string text) =>
        Regex.IsMatch(text, @"^[A-HJ-Z][.)][ \t]+\S", RegexOptions.CultureInvariant);

    private static string NormalizeText(string? text) =>
        Regex.Replace(text ?? string.Empty, @"\s+", " ").Trim();
}
