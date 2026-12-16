using System;
using System.Collections.Generic;

namespace WebsiteMarkdownExtractor.Naming;

/// <summary>
/// Source information required for frontmatter.
/// </summary>
public class ProvenanceSource
{
    /// <summary>Source site identifier (e.g., "example.com").</summary>
    public required string SourceSite { get; set; }

    /// <summary>Relative path from website root to source HTML file, using forward slashes.</summary>
    public required string SourceHtml { get; set; }

    /// <summary>Title of the page.</summary>
    public required string Title { get; set; }

    /// <summary>Author, if reliably established.</summary>
    public string? Author { get; set; }

    /// <summary>Date, if reliably established (e.g., from metadata or frontmatter).</summary>
    public string? Date { get; set; }

    public string? PublicationDate { get; set; }
    public string? ModificationDate { get; set; }
    public string? OriginalDateText { get; set; }
    public string? Category { get; set; }
    public string? Language { get; set; }
    public double? AuthorConfidence { get; set; }
    public double? DateConfidence { get; set; }

    /// <summary>Original URL of the page, if available and reliable.</summary>
    public string? OriginalUrl { get; set; }

    /// <summary>Content selector used to extract content (if applicable).</summary>
    public string? ContentSelector { get; set; }

    /// <summary>Template ID matched during extraction.</summary>
    public string? TemplateId { get; set; }

    /// <summary>Extraction confidence (0.0 to 1.0), if measured.</summary>
    public double? ExtractionConfidence { get; set; }

    public string? ConfidenceModelVersion { get; set; }
    public string? SelectionSource { get; set; }
    public string? Disposition { get; set; }
}

/// <summary>
/// Generated output with fingerprint for detecting human edits.
/// </summary>
public class GeneratedOutput
{
    /// <summary>The complete Markdown content (including frontmatter).</summary>
    public required string Content { get; set; }

    /// <summary>SHA-256 hex fingerprint of the generated output.</summary>
    public required string OutputFingerprint { get; set; }
}

/// <summary>
/// Source fingerprint information for change detection.
/// </summary>
public class SourceFingerprintInfo
{
    /// <summary>SHA-256 hex fingerprint of source HTML bytes.</summary>
    public required string Fingerprint { get; set; }

    /// <summary>Byte length of source HTML (may be stored as optimization evidence).</summary>
    public long SourceBytes { get; set; }
}
