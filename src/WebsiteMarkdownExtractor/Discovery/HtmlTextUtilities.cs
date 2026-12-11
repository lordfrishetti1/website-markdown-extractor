using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace WebsiteMarkdownExtractor.Discovery;

internal static class HtmlTextUtilities
{
    public static string GetVisibleText(IElement? root)
    {
        if (root is null || IsExplicitlyHidden(root))
        {
            return string.Empty;
        }

        var content = root.Clone(true) as IElement;
        if (content is null)
        {
            return NormalizeWhitespace(root.TextContent);
        }

        foreach (var element in content.QuerySelectorAll(
                     "script, style, noscript, template, [hidden], [aria-hidden='true'], input, textarea, select, button")
                 .ToArray())
        {
            element.Remove();
        }

        foreach (var element in content.QuerySelectorAll("*")
                     .Where(IsExplicitlyHidden)
                     .ToArray())
        {
            element.Remove();
        }

        return NormalizeWhitespace(content.TextContent);
    }

    public static string NormalizeWhitespace(string value) =>
        Regex.Replace(value, @"\s+", " ", RegexOptions.CultureInvariant).Trim();

    public static bool IsExplicitlyHidden(IElement element)
    {
        if (element.HasAttribute("hidden") ||
            string.Equals(
                element.GetAttribute("aria-hidden")?.Trim(),
                "true",
                StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var style = element.GetAttribute("style");
        return !string.IsNullOrWhiteSpace(style) &&
               (Regex.IsMatch(
                    style,
                    @"(?:^|;)\s*display\s*:\s*none(?:\s*!important)?\s*(?:;|$)",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
                Regex.IsMatch(
                    style,
                    @"(?:^|;)\s*visibility\s*:\s*hidden(?:\s*!important)?\s*(?:;|$)",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
    }
}
