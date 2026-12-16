using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace WebsiteMarkdownExtractor.Review;

internal static class ReviewMarkdownRenderer
{
    private static readonly Regex LinkPattern = new(
        @"\[([^\]]+)\]\((https?://[^)\s]+)\)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex InlineCodePattern = new(
        @"`([^`]+)`",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex StrongPattern = new(
        @"\*\*([^*]+)\*\*",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex EmphasisPattern = new(
        @"(?<!\*)\*([^*]+)\*(?!\*)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string Render(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
        var html = new StringBuilder();
        var paragraph = new List<string>();
        var listTag = "";
        var inCodeBlock = false;
        var code = new StringBuilder();

        void FlushParagraph()
        {
            if (paragraph.Count == 0)
            {
                return;
            }

            html.Append("<p>").Append(RenderInline(string.Join(" ", paragraph))).AppendLine("</p>");
            paragraph.Clear();
        }

        void CloseList()
        {
            if (listTag.Length == 0)
            {
                return;
            }

            html.Append("</").Append(listTag).AppendLine(">");
            listTag = "";
        }

        foreach (var line in lines)
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                FlushParagraph();
                CloseList();
                if (inCodeBlock)
                {
                    html.Append("<pre><code>").Append(WebUtility.HtmlEncode(code.ToString()))
                        .AppendLine("</code></pre>");
                    code.Clear();
                }

                inCodeBlock = !inCodeBlock;
                continue;
            }

            if (inCodeBlock)
            {
                if (code.Length > 0)
                {
                    code.AppendLine();
                }

                code.Append(line);
                continue;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                FlushParagraph();
                CloseList();
                continue;
            }

            var trimmed = line.Trim();
            if (trimmed.StartsWith("#", StringComparison.Ordinal))
            {
                FlushParagraph();
                CloseList();
                var level = Math.Min(6, trimmed.TakeWhile(character => character == '#').Count());
                if (level > 0 && trimmed.Length > level && trimmed[level] == ' ')
                {
                    var text = trimmed[(level + 1)..];
                    html.Append("<h").Append(level).Append('>')
                        .Append(RenderInline(text))
                        .Append("</h").Append(level).AppendLine(">");
                    continue;
                }
            }

            if (trimmed.StartsWith("> ", StringComparison.Ordinal))
            {
                FlushParagraph();
                CloseList();
                html.Append("<blockquote><p>")
                    .Append(RenderInline(trimmed[2..]))
                    .AppendLine("</p></blockquote>");
                continue;
            }

            var isOrdered = trimmed.Length > 2 &&
                            char.IsDigit(trimmed[0]) &&
                            trimmed[1] == '.' &&
                            trimmed[2] == ' ';
            var isUnordered = trimmed.StartsWith("- ", StringComparison.Ordinal) ||
                              trimmed.StartsWith("* ", StringComparison.Ordinal);
            if (isOrdered || isUnordered)
            {
                FlushParagraph();
                var desiredTag = isOrdered ? "ol" : "ul";
                if (listTag != desiredTag)
                {
                    CloseList();
                    html.Append('<').Append(desiredTag).AppendLine(">");
                    listTag = desiredTag;
                }

                html.Append("<li>")
                    .Append(RenderInline(isOrdered ? trimmed[3..] : trimmed[2..]))
                    .AppendLine("</li>");
                continue;
            }

            CloseList();
            paragraph.Add(trimmed);
        }

        FlushParagraph();
        CloseList();
        if (inCodeBlock)
        {
            html.Append("<pre><code>").Append(WebUtility.HtmlEncode(code.ToString()))
                .AppendLine("</code></pre>");
        }

        return html.ToString();
    }

    private static string RenderInline(string value)
    {
        var encoded = WebUtility.HtmlEncode(value);
        encoded = LinkPattern.Replace(encoded, match =>
        {
            var label = match.Groups[1].Value;
            var url = match.Groups[2].Value;
            if (!Uri.TryCreate(WebUtility.HtmlDecode(url), UriKind.Absolute, out var uri) ||
                uri.Scheme is not ("http" or "https"))
            {
                return label;
            }

            return $"<a href=\"{WebUtility.HtmlEncode(uri.AbsoluteUri)}\" rel=\"noreferrer noopener\">{label}</a>";
        });
        encoded = InlineCodePattern.Replace(encoded, "<code>$1</code>");
        encoded = StrongPattern.Replace(encoded, "<strong>$1</strong>");
        return EmphasisPattern.Replace(encoded, "<em>$1</em>");
    }
}
