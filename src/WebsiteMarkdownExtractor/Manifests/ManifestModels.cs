using System;
using System.Collections.Generic;

using WebsiteMarkdownExtractor.Reporting;

namespace WebsiteMarkdownExtractor.Manifests;

/// <summary>
/// Processing status for a document or website.
/// </summary>
public enum ProcessingStatus
{
    /// <summary>Processing hasn't started.</summary>
    Pending = 0,

    /// <summary>Successfully processed and output written.</summary>
    Success = 1,

    /// <summary>Skipped due to policy or configuration.</summary>
    Skipped = 2,

    /// <summary>Failed with error.</summary>
    Failed = 3,

    /// <summary>Requires human review.</summary>
    RequiresReview = 4
}

/// <summary>
/// Represents a single processed page in the per-website manifest.
/// </summary>
public sealed class PerSiteManifestPageEntry
{
    /// <summary>Source site identifier.</summary>
    public required string SourceSite { get; set; }

    /// <summary>Normalized relative path from website source root (forward slashes).</summary>
    public required string SourceHtml { get; set; }

    /// <summary>Detected page title.</summary>
    public string? Title { get; set; }

    /// <summary>Source where title was detected.</summary>
    public string? TitleSource { get; set; }

    /// <summary>Preferred filename before sanitization.</summary>
    public string? PreferredFilename { get; set; }

    /// <summary>Sanitized base filename (without .md).</summary>
    public required string SanitizedBaseName { get; set; }

    /// <summary>Final assigned filename (without .md) after collision resolution.</summary>
    public required string FinalFilename { get; set; }

    /// <summary>Relative output path from output root (forward slashes).</summary>
    public required string RelativeOutputPath { get; set; }

    /// <summary>Collision group ID if part of a collision group.</summary>
    public string? CollisionGroupId { get; set; }

    /// <summary>Method used to resolve collision (if applicable).</summary>
    public string? CollisionResolutionMethod { get; set; }

    /// <summary>Matched profile name or ID.</summary>
    public string? MatchedProfile { get; set; }

    /// <summary>Matched configuration rule or selector ID.</summary>
    public string? MatchedRule { get; set; }

    /// <summary>Template ID matched during processing.</summary>
    public string? TemplateId { get; set; }

    /// <summary>Content selector used for extraction.</summary>
    public string? ContentSelector { get; set; }

    /// <summary>Extraction method used when no CSS selector is the defining source.</summary>
    public string? ExtractionMethod { get; set; }

    /// <summary>Meaningful readable character count from the selected content.</summary>
    public int MeaningfulCharacterCount { get; set; }

    /// <summary>Meaningful readable word count from the selected content.</summary>
    public int MeaningfulWordCount { get; set; }

    /// <summary>Link density for the selected content.</summary>
    public double? LinkDensity { get; set; }

    /// <summary>Error or non-content classification status.</summary>
    public string? ErrorPageStatus { get; set; }

    /// <summary>Active-content elements, attributes, or URLs removed during sanitization.</summary>
    public IReadOnlyList<string> SanitizationDecisions { get; set; } = Array.Empty<string>();

    /// <summary>Table classification and conversion decisions.</summary>
    public IReadOnlyList<string> TableConversions { get; set; } = Array.Empty<string>();

    /// <summary>Conservative boilerplate detection decisions.</summary>
    public IReadOnlyList<string> BoilerplateDecisions { get; set; } = Array.Empty<string>();

    public string? Author { get; set; }
    public string? PublicationDate { get; set; }
    public string? ModificationDate { get; set; }
    public string? OriginalDateText { get; set; }
    public string? Category { get; set; }
    public IReadOnlyList<string> TitleEvidence { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> MetadataEvidence { get; set; } = Array.Empty<string>();
    public string? DetectedLanguage { get; set; }
    public double? MetadataConfidence { get; set; }
    public double? LanguageConfidence { get; set; }
    public IReadOnlyList<string> MissingImages { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> AssetReferences { get; set; } = Array.Empty<string>();
    public string? ExactDuplicateGroupId { get; set; }
    public IReadOnlyList<string> NearDuplicateGroupIds { get; set; } = Array.Empty<string>();
    public bool OutputQualityValid { get; set; }
    public bool OutputQualityRequiresReview { get; set; }
    public IReadOnlyList<string> OutputQualityDiagnostics { get; set; } = Array.Empty<string>();

    /// <summary>Extraction confidence (0.0 to 1.0).</summary>
    public double? ExtractionConfidence { get; set; }

    /// <summary>Additive confidence-model details. Legacy ExtractionConfidence remains the candidate heuristic.</summary>
    public Reporting.ConfidenceModelResult? ConfidenceModel { get; set; }

    /// <summary>SHA-256 hex fingerprint of source HTML.</summary>
    public string? SourceFingerprint { get; set; }

    /// <summary>SHA-256 hex fingerprint of generated output.</summary>
    public string? OutputFingerprint { get; set; }

    /// <summary>Processing status.</summary>
    public required ProcessingStatus Status { get; set; }

    /// <summary>Warning messages encountered during processing.</summary>
    public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();

    /// <summary>Timestamp of successful processing (may be null if not tracked).</summary>
    public DateTime? ProcessedAt { get; set; }
}

/// <summary>
/// Represents the entire manifest for a website.
/// </summary>
public sealed class PerSiteManifest
{
    /// <summary>Manifest format version.</summary>
    public required string ManifestVersion { get; set; }

    /// <summary>Extractor version that created this manifest.</summary>
    public required string ExtractorVersion { get; set; }

    /// <summary>SHA-256 hex fingerprint of configuration used.</summary>
    public string? ConfigurationFingerprint { get; set; }

    /// <summary>Source site identifier.</summary>
    public required string SourceSite { get; set; }

    /// <summary>Source root directory path.</summary>
    public string? SourceRoot { get; set; }

    /// <summary>Output directory path for this website.</summary>
    public required string OutputDirectory { get; set; }

    /// <summary>All processed pages.</summary>
    public required IReadOnlyList<PerSiteManifestPageEntry> Pages { get; set; }

    /// <summary>Total HTML files discovered for this website.</summary>
    public int TotalDiscoveredFiles { get; set; }

    /// <summary>Total HTML files successfully processed.</summary>
    public int TotalSuccessfulFiles { get; set; }

    /// <summary>Total HTML files skipped.</summary>
    public int TotalSkippedFiles { get; set; }

    /// <summary>Total HTML files that failed.</summary>
    public int TotalFailedFiles { get; set; }

    /// <summary>Warnings at website level.</summary>
    public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();

    /// <summary>Overall processing status.</summary>
    public required ProcessingStatus Status { get; set; }

    /// <summary>Timestamp of manifest creation (may be null if not tracked).</summary>
    public DateTime? CreatedAt { get; set; }

    /// <summary>Timestamp of last update (may be null if not tracked).</summary>
    public DateTime? UpdatedAt { get; set; }
    public string? MigrationStatus { get; set; }
    public bool? MigrationRequiresReview { get; set; }
    public IReadOnlyList<string> MigrationDiagnostics { get; set; } = Array.Empty<string>();
}

/// <summary>
/// Represents a website entry in the collection manifest.
/// </summary>
public sealed class CollectionManifestWebsiteEntry
{
    /// <summary>Source site identifier.</summary>
    public required string SourceSite { get; set; }

    /// <summary>Primary hostnames for this website.</summary>
    public IReadOnlyList<string> Hostnames { get; set; } = Array.Empty<string>();

    /// <summary>Source root directories for this website.</summary>
    public IReadOnlyList<string> SourceDirectories { get; set; } = Array.Empty<string>();

    /// <summary>Output directory name (relative to collection output root).</summary>
    public required string OutputDirectory { get; set; }

    /// <summary>Output mode (e.g., flat-per-site, mirrored-per-site).</summary>
    public string? OutputMode { get; set; }

    /// <summary>Path to per-website manifest file.</summary>
    public string? ManifestPath { get; set; }

    /// <summary>Discovery confidence (0.0 to 1.0).</summary>
    public double DiscoveryConfidence { get; set; }

    /// <summary>Whether this website discovery is provisional/uncertain.</summary>
    public bool IsProvisional { get; set; }

    /// <summary>Whether this website discovery is ambiguous.</summary>
    public bool IsAmbiguous { get; set; }

    /// <summary>Configured website name that established this mapping, if any.</summary>
    public string? ConfiguredWebsiteName { get; set; }

    /// <summary>Evidence used to discover or classify this website.</summary>
    public IReadOnlyList<ManifestDiscoveryEvidence> DiscoveryEvidence { get; set; } = Array.Empty<ManifestDiscoveryEvidence>();

    /// <summary>HTML files discovered for this website.</summary>
    public int DiscoveredFiles { get; set; }

    /// <summary>HTML files successfully processed.</summary>
    public int ProcessedFiles { get; set; }

    /// <summary>Markdown files generated.</summary>
    public int GeneratedMarkdownFiles { get; set; }

    /// <summary>Processing status for this website.</summary>
    public required ProcessingStatus Status { get; set; }

    /// <summary>Warnings for this website.</summary>
    public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();

    /// <summary>References to reports produced for this website.</summary>
    public IReadOnlyList<string> ReportReferences { get; set; } = Array.Empty<string>();
    public string? MigrationStatus { get; set; }
    public bool? MigrationRequiresReview { get; set; }
}

/// <summary>
/// Discovery evidence persisted in a collection manifest.
/// </summary>
public sealed record ManifestDiscoveryEvidence(
    string Type,
    string Detail,
    string? SourceRelativePath);

/// <summary>
/// Represents the collection-level manifest.
/// </summary>
public sealed class CollectionManifest
{
    /// <summary>Manifest format version.</summary>
    public required string ManifestVersion { get; set; }

    /// <summary>Extractor version that created this manifest.</summary>
    public required string ExtractorVersion { get; set; }

    /// <summary>Source root directory path.</summary>
    public required string SourceRoot { get; set; }

    /// <summary>Collection output directory path.</summary>
    public required string OutputRoot { get; set; }

    /// <summary>All discovered websites.</summary>
    public required IReadOnlyList<CollectionManifestWebsiteEntry> Websites { get; set; }

    /// <summary>Configured website names that were part of the run.</summary>
    public IReadOnlyList<string> ConfiguredWebsites { get; set; } = Array.Empty<string>();

    /// <summary>Total websites discovered.</summary>
    public int TotalWebsitesDiscovered { get; set; }

    /// <summary>Total websites processed.</summary>
    public int TotalWebsitesProcessed { get; set; }

    /// <summary>Total HTML files discovered across all websites.</summary>
    public int TotalDiscoveredFiles { get; set; }

    /// <summary>Total HTML files successfully processed.</summary>
    public int TotalProcessedFiles { get; set; }

    /// <summary>Total Markdown files generated.</summary>
    public int TotalGeneratedMarkdownFiles { get; set; }

    /// <summary>Collection-level processing status.</summary>
    public required ProcessingStatus Status { get; set; }

    /// <summary>Collection-level warnings.</summary>
    public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();

    /// <summary>References to collection-level reports produced by the run.</summary>
    public IReadOnlyList<string> ReportReferences { get; set; } = Array.Empty<string>();

    /// <summary>Timestamp of manifest creation (may be null if not tracked).</summary>
    public DateTime? CreatedAt { get; set; }

    /// <summary>Timestamp of last update (may be null if not tracked).</summary>
    public DateTime? UpdatedAt { get; set; }
    public string? MigrationStatus { get; set; }
    public bool? MigrationRequiresReview { get; set; }
    public IReadOnlyList<string> MigrationDiagnostics { get; set; } = Array.Empty<string>();
}
