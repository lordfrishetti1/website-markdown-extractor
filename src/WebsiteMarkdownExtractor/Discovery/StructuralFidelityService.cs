using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using WebsiteMarkdownExtractor.Markdown;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class StructuralFidelityService
{
    public StructuralFidelityResult Evaluate(
        IHtmlDocument document,
        string markdown,
        IReadOnlyList<Markdown.TableRetentionInfo>? tables)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(markdown);

        var evidence = new List<string>();
        var issues = 0;
        var observed = 0;

        AddElementEvidence(
            document,
            markdown,
            "heading",
            "h1, h2, h3, h4, h5, h6",
            CountMarkdownHeadings(markdown),
            evidence,
            ref observed,
            ref issues);

        AddElementEvidence(
            document,
            markdown,
            "paragraph",
            "p",
            CountMarkdownParagraphBoundaries(markdown),
            evidence,
            ref observed,
            ref issues);

        AddElementEvidence(
            document,
            markdown,
            "list",
            "ul, ol",
            CountMarkdownListLines(markdown),
            evidence,
            ref observed,
            ref issues);

        AddElementEvidence(
            document,
            markdown,
            "blockquote",
            "blockquote",
            CountMarkdownBlockquotes(markdown),
            evidence,
            ref observed,
            ref issues);

        AddElementEvidence(
            document,
            markdown,
            "image",
            "img",
            CountMarkdownImages(markdown),
            evidence,
            ref observed,
            ref issues,
            missingAllowed: true);

        AddElementEvidence(
            document,
            markdown,
            "preformatted",
            "pre",
            CountMarkdownFences(markdown),
            evidence,
            ref observed,
            ref issues);

        AddEmphasisEvidence(document, markdown, evidence, ref observed, ref issues);

        if (tables is not null)
        {
            foreach (var table in tables)
            {
                observed++;
                if (table.Action == "markdown-table")
                {
                    evidence.Add($"table:markdown:{table.Kind}");
                }
                else if (table.Action == "retain-html")
                {
                    evidence.Add($"table:safe-html:{table.Kind}:{table.Confidence:F2}");
                }
                else
                {
                    evidence.Add($"table:{table.Action}:{table.Kind}");
                }
            }
        }

        var sourceTableCount = document.QuerySelectorAll("table").Length;
        if (sourceTableCount > 0)
        {
            observed++;
            var reportedTableCount = tables?.Count ?? 0;
            if (reportedTableCount == sourceTableCount)
            {
                evidence.Add($"table-count:{sourceTableCount}:reported");
            }
            else
            {
                issues++;
                evidence.Add($"table-count:source-{sourceTableCount}:reported-{reportedTableCount}");
            }
        }

        if (observed == 0)
            return new StructuralFidelityResult("not-observed", evidence);
        if (issues == 0)
            return new StructuralFidelityResult("preserved", evidence);
        if (issues <= 1)
            return new StructuralFidelityResult("partial", evidence);
        return new StructuralFidelityResult("uncertain", evidence);
    }

    private static void AddElementEvidence(
        IHtmlDocument document,
        string markdown,
        string category,
        string selector,
        int markdownCount,
        ICollection<string> evidence,
        ref int observed,
        ref int issues,
        bool missingAllowed = false)
    {
        var sourceCount = document.QuerySelectorAll(selector).Length;
        if (sourceCount == 0)
            return;

        observed++;
        if (markdownCount >= sourceCount)
        {
            evidence.Add($"{category}:source-{sourceCount}:markdown-{markdownCount}");
        }
        else if (missingAllowed)
        {
            evidence.Add($"{category}:source-{sourceCount}:markdown-{markdownCount}:policy-or-missing");
        }
        else
        {
            issues++;
            evidence.Add($"{category}:source-{sourceCount}:markdown-{markdownCount}:count-difference");
        }
    }

    private static void AddEmphasisEvidence(
        IHtmlDocument document,
        string markdown,
        ICollection<string> evidence,
        ref int observed,
        ref int issues)
    {
        var sourceCount = document.QuerySelectorAll("strong, b, em, i, sup, sub").Length;
        if (sourceCount == 0)
            return;

        observed++;
        var markdownCount =
            Regex.Matches(markdown, @"(?:\*\*[^*]+\*\*|__[^_]+__|(^|[^*])\*[^*\r\n]+\*|(^|[^_])_[^_\r\n]+_)")
                .Count +
            Regex.Matches(markdown, @"<sup>|<sub>|</sup>|</sub>")
                .Count;
        if (markdownCount >= sourceCount)
        {
            evidence.Add($"inline-emphasis:source-{sourceCount}:markdown-{markdownCount}");
        }
        else
        {
            issues++;
            evidence.Add($"inline-emphasis:source-{sourceCount}:markdown-{markdownCount}:count-difference");
        }
    }

    private static int CountMarkdownHeadings(string markdown) =>
        Regex.Matches(markdown, @"(?m)^#{1,6}\s+\S", RegexOptions.CultureInvariant).Count;

    private static int CountMarkdownParagraphBoundaries(string markdown) =>
        Regex.Matches(markdown, @"(?m)^[^\r\n#>*`-].*\S", RegexOptions.CultureInvariant).Count;

    private static int CountMarkdownListLines(string markdown) =>
        Regex.Matches(markdown, @"(?m)^\s*(?:[-*+]\s+|\d+[.)]\s+)", RegexOptions.CultureInvariant).Count;

    private static int CountMarkdownBlockquotes(string markdown) =>
        Regex.Matches(markdown, @"(?m)^>\s*", RegexOptions.CultureInvariant).Count;

    private static int CountMarkdownImages(string markdown) =>
        Regex.Matches(markdown, @"!\[[^\]]*\]\([^)]*\)", RegexOptions.CultureInvariant).Count;

    private static int CountMarkdownFences(string markdown) =>
        Regex.Matches(markdown, @"(?m)^```", RegexOptions.CultureInvariant).Count / 2;
}
