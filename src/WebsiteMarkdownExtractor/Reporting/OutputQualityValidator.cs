using System.Text.RegularExpressions;
using YamlDotNet.RepresentationModel;

namespace WebsiteMarkdownExtractor.Reporting;

public sealed class OutputQualityValidator
{
    public OutputQualityResult Validate(
        string fullOutput,
        string qualityMode = "balanced")
    {
        ArgumentNullException.ThrowIfNull(fullOutput);

        var diagnostics = new List<OutputQualityDiagnostic>();
        var normalizedMode = string.Equals(qualityMode, "strict",
            StringComparison.OrdinalIgnoreCase)
            ? "strict"
            : "balanced";

        if (!TrySplitFrontmatter(fullOutput, out var frontmatter, out var body))
        {
            diagnostics.Add(new OutputQualityDiagnostic(
                "frontmatter",
                "missing-delimiters",
                "Opening and closing YAML frontmatter delimiters are missing or incomplete.",
                true));
            return BuildResult(diagnostics);
        }

        ValidateYaml(frontmatter, diagnostics);
        ValidateMarkdown(body, normalizedMode, diagnostics);

        return BuildResult(diagnostics);
    }

    private static void ValidateYaml(
        string yaml,
        ICollection<OutputQualityDiagnostic> diagnostics)
    {
        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(yaml));
            if (stream.Documents.Count != 1 ||
                stream.Documents[0].RootNode is not YamlMappingNode mapping)
            {
                diagnostics.Add(new OutputQualityDiagnostic(
                    "frontmatter",
                    "yaml-root",
                    "Frontmatter must contain a single YAML mapping.",
                    true));
                return;
            }

            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in mapping.Children)
            {
                if (pair.Key is not YamlScalarNode key)
                {
                    diagnostics.Add(new OutputQualityDiagnostic(
                        "frontmatter",
                        "non-scalar-key",
                        "Frontmatter contains a non-scalar YAML key.",
                        true));
                    continue;
                }
                if (!keys.Add(key.Value ?? string.Empty))
                {
                    diagnostics.Add(new OutputQualityDiagnostic(
                        "frontmatter",
                        "duplicate-key",
                        $"Frontmatter contains duplicate key '{key.Value}'.",
                        true));
                }
            }

            foreach (var required in new[] {
                         "title", "source_site", "source_html", "output_fingerprint" })
            {
                if (!mapping.Children.Keys.OfType<YamlScalarNode>()
                        .Any(key => string.Equals(
                            key.Value,
                            required,
                            StringComparison.Ordinal)))
                {
                    diagnostics.Add(new OutputQualityDiagnostic(
                        "frontmatter",
                        "missing-required-key",
                        $"Frontmatter is missing required key '{required}'.",
                        true));
                }
            }

            var fingerprintPair = mapping.Children
                .SingleOrDefault(pair =>
                    pair.Key is YamlScalarNode key &&
                    key.Value == "output_fingerprint");
            if (fingerprintPair.Key is not null &&
                fingerprintPair.Value is YamlScalarNode fingerprintNode &&
                (fingerprintNode.Value?.Length ?? 0) != 64)
            {
                diagnostics.Add(new OutputQualityDiagnostic(
                    "frontmatter",
                    "invalid-output-fingerprint",
                    "The output_fingerprint value is not a 64-character SHA-256 fingerprint.",
                    true));
            }
        }
        catch (Exception exception) when (
            exception is YamlDotNet.Core.YamlException ||
            exception is InvalidOperationException ||
            exception is IOException ||
            exception is ArgumentException)
        {
            diagnostics.Add(new OutputQualityDiagnostic(
                "frontmatter",
                "yaml-syntax",
                $"Frontmatter YAML could not be parsed: {exception.Message}",
                true));
        }
    }

    private static void ValidateMarkdown(
        string body,
        string qualityMode,
        ICollection<OutputQualityDiagnostic> diagnostics)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            diagnostics.Add(new OutputQualityDiagnostic(
                "content",
                "empty-output",
                "Generated Markdown has no document body.",
                true));
        }
        else
        {
            var wordCount = Regex.Matches(body, @"\b[\p{L}\p{N}]+\b")
                .Count;
            if (wordCount < 5)
            {
                diagnostics.Add(new OutputQualityDiagnostic(
                    "content",
                    "nearly-empty-output",
                    $"Generated Markdown contains only {wordCount} word(s).",
                    false));
            }

            var visibleLinks = Regex.Matches(body, @"!?\[[^\]]*\]\([^)]*\)")
                .Count;
            var brokenLinks = Regex.Matches(body, @"!?\[[^\]]*\]\(\s*\)")
                .Count;
            if (brokenLinks > 0)
            {
                diagnostics.Add(new OutputQualityDiagnostic(
                    "markdown",
                    "broken-link",
                    $"Generated Markdown contains {brokenLinks} empty link/image destination(s).",
                    true));
            }

            var unsafeScript = Regex.IsMatch(
                body,
                @"<\s*(script|iframe|object|embed|applet)\b|javascript\s*:|vbscript\s*:|on[a-z]+\s*=",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (unsafeScript)
            {
                diagnostics.Add(new OutputQualityDiagnostic(
                    "sanitization",
                    "unsafe-active-content",
                    "Generated Markdown contains executable or unsafe active content.",
                    true));
            }

            var suspiciousEmphasis =
                body.Contains("****", StringComparison.Ordinal) ||
                body.Contains("____", StringComparison.Ordinal) ||
                Regex.IsMatch(body, @"^###[^ \r\n]", RegexOptions.Multiline | RegexOptions.CultureInvariant);
            if (suspiciousEmphasis)
            {
                diagnostics.Add(new OutputQualityDiagnostic(
                    "markdown",
                    "suspicious-emphasis",
                    "Generated Markdown contains suspicious emphasis or broken heading markers.",
                    false));
            }

            var rawHtml = Regex.Matches(
                    body,
                    @"<(?!/?(?:table|thead|tbody|tfoot|tr|th|td|img|p|br|hr)\b)[a-z][^>]*>",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
                .Count;
            if (rawHtml > 0)
            {
                diagnostics.Add(new OutputQualityDiagnostic(
                    "markdown",
                    "unexpected-raw-html",
                    $"Generated Markdown contains {rawHtml} unexpected raw HTML element(s).",
                    qualityMode == "strict"));
            }

            if (Regex.Matches(body, @"^#{7,}\s", RegexOptions.Multiline).Count > 0)
            {
                diagnostics.Add(new OutputQualityDiagnostic(
                    "markdown",
                    "invalid-heading-depth",
                    "Generated Markdown contains heading syntax deeper than H6.",
                    true));
            }

            if (Regex.IsMatch(body, @"```[^`]*$", RegexOptions.Singleline))
            {
                diagnostics.Add(new OutputQualityDiagnostic(
                    "markdown",
                    "unterminated-code-fence",
                    "Generated Markdown contains an unterminated fenced code block.",
                    true));
            }
        }
    }

    private static bool TrySplitFrontmatter(
        string output,
        out string yaml,
        out string body)
    {
        yaml = string.Empty;
        body = output;
        var normalized = output.Replace("\r\n", "\n");
        if (!normalized.StartsWith("---\n", StringComparison.Ordinal))
        {
            return false;
        }
        var closing = normalized.IndexOf("\n---", 4, StringComparison.Ordinal);
        if (closing < 0)
        {
            return false;
        }
        yaml = normalized.Substring(4, closing - 4).Trim();
        var bodyStart = closing + 4;
        if (bodyStart < normalized.Length && normalized[bodyStart] == '\n')
        {
            bodyStart++;
        }
        body = normalized[bodyStart..];
        return true;
    }

    private static OutputQualityResult BuildResult(
        IReadOnlyList<OutputQualityDiagnostic> diagnostics)
    {
        var errors = diagnostics.Where(item => item.IsError).ToArray();
        var recommendations = diagnostics.Where(item => !item.IsError).ToArray();
        return new OutputQualityResult
        {
            IsValid = errors.Length == 0,
            RequiresReview = recommendations.Length > 0,
            Diagnostics = diagnostics
        };
    }
}
