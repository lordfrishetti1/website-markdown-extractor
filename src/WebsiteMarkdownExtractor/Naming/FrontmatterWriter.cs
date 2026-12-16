using System;
using System.Text;

namespace WebsiteMarkdownExtractor.Naming;

/// <summary>
/// Generates valid YAML frontmatter for Markdown documents with proper escaping and quoting.
/// </summary>
public static class FrontmatterWriter
{
    /// <summary>
    /// Generates YAML frontmatter from provenance source and output fingerprint.
    /// </summary>
    /// <param name="source">Source provenance information.</param>
    /// <param name="outputFingerprint">SHA-256 fingerprint of the generated output.</param>
    /// <returns>Complete frontmatter including opening and closing --- delimiters.</returns>
    public static string GenerateFrontmatter(ProvenanceSource source, string outputFingerprint)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (string.IsNullOrEmpty(source.SourceSite)) throw new ArgumentException("SourceSite is required", nameof(source));
        if (string.IsNullOrEmpty(source.SourceHtml)) throw new ArgumentException("SourceHtml is required", nameof(source));
        if (string.IsNullOrEmpty(source.Title)) throw new ArgumentException("Title is required", nameof(source));
        if (string.IsNullOrEmpty(outputFingerprint)) throw new ArgumentException("OutputFingerprint is required", nameof(outputFingerprint));

        var sb = new StringBuilder();
        sb.AppendLine("---");

        // Required fields
        sb.Append("title: ").AppendLine(QuoteYamlString(source.Title));
        sb.Append("source_site: ").AppendLine(QuoteYamlString(source.SourceSite));
        sb.Append("source_html: ").AppendLine(QuoteYamlString(NormalizeSourceHtmlPath(source.SourceHtml)));
        sb.Append("output_fingerprint: ").AppendLine(QuoteYamlString(outputFingerprint));

        // Optional fields - only include if present and reliable
        if (!string.IsNullOrEmpty(source.Author))
        {
            sb.Append("author: ").AppendLine(QuoteYamlString(source.Author));
        }

        if (!string.IsNullOrEmpty(source.Date))
        {
            sb.Append("date: ").AppendLine(QuoteYamlString(source.Date));
        }

        if (!string.IsNullOrEmpty(source.PublicationDate))
        {
            sb.Append("publication_date: ").AppendLine(QuoteYamlString(source.PublicationDate));
        }

        if (!string.IsNullOrEmpty(source.OriginalDateText))
        {
            sb.Append("original_date_text: ").AppendLine(QuoteYamlString(source.OriginalDateText));
        }

        if (!string.IsNullOrEmpty(source.ModificationDate))
        {
            sb.Append("modification_date: ").AppendLine(QuoteYamlString(source.ModificationDate));
        }

        if (!string.IsNullOrEmpty(source.Category))
        {
            sb.Append("category: ").AppendLine(QuoteYamlString(source.Category));
        }

        if (!string.IsNullOrEmpty(source.Language))
        {
            sb.Append("language: ").AppendLine(QuoteYamlString(source.Language));
        }

        if (source.AuthorConfidence.HasValue)
        {
            sb.Append("author_confidence: ").AppendLine(source.AuthorConfidence.Value.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
        }

        if (source.DateConfidence.HasValue)
        {
            sb.Append("date_confidence: ").AppendLine(source.DateConfidence.Value.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
        }

        if (!string.IsNullOrEmpty(source.OriginalUrl))
        {
            sb.Append("original_url: ").AppendLine(QuoteYamlString(source.OriginalUrl));
        }

        if (!string.IsNullOrEmpty(source.ContentSelector))
        {
            sb.Append("content_selector: ").AppendLine(QuoteYamlString(source.ContentSelector));
        }

        if (!string.IsNullOrEmpty(source.TemplateId))
        {
            sb.Append("template_id: ").AppendLine(QuoteYamlString(source.TemplateId));
        }

        if (source.ExtractionConfidence.HasValue && source.ExtractionConfidence.Value >= 0 && source.ExtractionConfidence.Value <= 1)
        {
            sb.Append("extraction_confidence: ").AppendLine(source.ExtractionConfidence.Value.ToString("F4"));
        }

        if (!string.IsNullOrEmpty(source.ConfidenceModelVersion))
        {
            sb.Append("confidence_model_version: ").AppendLine(QuoteYamlString(source.ConfidenceModelVersion));
        }

        if (!string.IsNullOrEmpty(source.SelectionSource))
        {
            sb.Append("selection_source: ").AppendLine(QuoteYamlString(source.SelectionSource));
        }

        if (!string.IsNullOrEmpty(source.Disposition))
        {
            sb.Append("disposition: ").AppendLine(QuoteYamlString(source.Disposition));
        }

        sb.AppendLine("---");

        return sb.ToString();
    }

    /// <summary>
    /// Normalizes source_html path to use forward slashes consistently and removes any leading slashes.
    /// </summary>
    /// <param name="path">Source HTML path (may contain backslashes or leading slash).</param>
    /// <returns>Normalized path with forward slashes only, no leading slash.</returns>
    public static string NormalizeSourceHtmlPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return string.Empty;

        // Replace backslashes with forward slashes
        string normalized = path.Replace('\\', '/');

        // Remove leading slashes
        normalized = normalized.TrimStart('/');

        return normalized;
    }

    /// <summary>
    /// Quotes and escapes a string for use as a YAML scalar value.
    /// </summary>
    /// <param name="value">The string to quote.</param>
    /// <returns>Quoted and escaped YAML string.</returns>
    public static string QuoteYamlString(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "\"\"";

        // If value contains special YAML characters, we must quote it
        // Special characters: : # { } [ ] , & * ! | > ' " % @ `
        // Also need to handle newlines, tabs, etc.

        bool needsQuoting = NeedsYamlQuoting(value);

        if (!needsQuoting)
            return "\"" + value + "\""; // Even simple strings should be quoted for consistency

        var sb = new StringBuilder();
        sb.Append('"');

        foreach (char c in value)
        {
            switch (c)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                case '\0':
                    sb.Append("\\0");
                    break;
                default:
                    if (char.IsControl(c))
                    {
                        // Escape other control characters
                        sb.AppendFormat("\\u{0:X4}", (int)c);
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    break;
            }
        }

        sb.Append('"');
        return sb.ToString();
    }

    /// <summary>
    /// Determines if a string requires quoting in YAML.
    /// </summary>
    private static bool NeedsYamlQuoting(string value)
    {
        // Empty strings need quoting
        if (string.IsNullOrEmpty(value))
            return true;

        // Check for leading/trailing whitespace
        if (char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[value.Length - 1]))
            return true;

        // Check for special YAML characters
        foreach (char c in value)
        {
            if (c == ':' || c == '#' || c == '{' || c == '}' || c == '[' || c == ']' ||
                c == ',' || c == '&' || c == '*' || c == '!' || c == '|' || c == '>' ||
                c == '\'' || c == '"' || c == '%' || c == '@' || c == '`' || c == '\\' ||
                c == '\n' || c == '\r' || c == '\t' || char.IsControl(c))
            {
                return true;
            }
        }

        return false;
    }
}
