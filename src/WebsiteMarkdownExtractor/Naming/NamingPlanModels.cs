using System;
using System.Collections.Generic;
using System.Linq;

namespace WebsiteMarkdownExtractor.Naming;

/// <summary>
/// Represents a single page's naming options and resolution state.
/// </summary>
public class PageNamingEntry
{
    /// <summary>Source website identifier.</summary>
    public required string SourceSite { get; set; }

    /// <summary>Relative path to source HTML from website root.</summary>
    public required string SourceHtml { get; set; }

    /// <summary>Detected title of the page.</summary>
    public required string Title { get; set; }

    /// <summary>Sanitized filename (without .md extension).</summary>
    public required string SanitizedBaseName { get; set; }

    /// <summary>Meaningful path components that can be used for disambiguation (e.g., directory names).</summary>
    public required IReadOnlyList<string> MeaningfulPathComponents { get; set; }

    /// <summary>Final assigned filename (without .md extension). Set by NamingPlanner.</summary>
    public string? FinalBaseName { get; set; }

    /// <summary>Collision group identifier if this entry is in a collision group.</summary>
    public string? CollisionGroupId { get; set; }

    /// <summary>Method used to resolve collision (if applicable).</summary>
    public CollisionResolutionMethod? ResolutionMethod { get; set; }

    /// <summary>Path components actually used in the final name.</summary>
    public IReadOnlyList<string> UsedDisambiguationComponents { get; set; } = Array.Empty<string>();

    /// <summary>Deterministic suffix used (if applicable).</summary>
    public string? DeterministicSuffix { get; set; }

    /// <summary>Whether this entry had an established name from a prior manifest.</summary>
    public bool HasEstablishedName { get; set; }

    /// <summary>The established name from manifest (if any).</summary>
    public string? EstablishedBaseName { get; set; }
}

/// <summary>
/// Represents a group of pages that have or would have the same filename.
/// </summary>
public class CollisionGroup
{
    /// <summary>Unique identifier for this collision group within a website.</summary>
    public required string GroupId { get; set; }

    /// <summary>All entries in this collision group, ordered for deterministic processing.</summary>
    public required IReadOnlyList<PageNamingEntry> Entries { get; set; }

    /// <summary>The base filename that all entries in this group share (before resolution).</summary>
    public required string SharedFileName { get; set; }

    /// <summary>Whether this collision was detected before any existing manifest files were checked.</summary>
    public bool IsNewCollision { get; set; }

    /// <summary>Detailed reason for this collision (e.g., "sanitized to same name", "case-insensitive match").</summary>
    public string Reason { get; set; } = "";
}

/// <summary>
/// Method used to resolve a filename collision.
/// </summary>
public enum CollisionResolutionMethod
{
    /// <summary>Name was retained from the manifest.</summary>
    EstablishedName = 1,

    /// <summary>Name from sanitized title (no collision).</summary>
    CleanTitle = 2,

    /// <summary>Title + nearest meaningful parent directory.</summary>
    MeaningfulParent = 3,

    /// <summary>Title + multiple path components.</summary>
    MeaningfulPath = 4,

    /// <summary>Title + source filename component.</summary>
    SourceFilename = 5,

    /// <summary>Title + deterministic suffix from source identity.</summary>
    DeterministicSuffix = 6
}

/// <summary>
/// Complete naming plan for all pages in a website.
/// </summary>
public class NamingPlan
{
    /// <summary>Source website identifier.</summary>
    public required string SourceSite { get; set; }

    /// <summary>All page naming entries for this website, ordered deterministically.</summary>
    public required IReadOnlyList<PageNamingEntry> AllEntries { get; set; }

    /// <summary>Collision groups detected in this website.</summary>
    public required IReadOnlyList<CollisionGroup> CollisionGroups { get; set; }

    /// <summary>Whether the plan is valid (no unresolved collisions).</summary>
    public bool IsValid { get; set; }

    /// <summary>Validation errors if IsValid is false.</summary>
    public IReadOnlyList<string> ValidationErrors { get; set; } = Array.Empty<string>();

    /// <summary>Get a naming entry by source HTML path (case-sensitive).</summary>
    public PageNamingEntry? GetEntry(string sourceHtml) => AllEntries.FirstOrDefault(e => e.SourceHtml == sourceHtml);

    /// <summary>Get all entries that resolved to a specific final filename.</summary>
    public IEnumerable<PageNamingEntry> GetEntriesByFinalName(string finalBaseName) =>
        AllEntries.Where(e => e.FinalBaseName == finalBaseName);
}

/// <summary>
/// Meaningful path component extracted from source HTML path.
/// </summary>
public class MeaningfulPathComponent
{
    /// <summary>The component text (e.g., "articles", "2023").</summary>
    public required string Component { get; set; }

    /// <summary>Distance from the filename (0 = immediate parent, 1 = grandparent, etc.).</summary>
    public int DepthFromEnd { get; set; }

    /// <summary>Whether this component is a numeric value (year, issue, volume, etc.).</summary>
    public bool IsNumeric { get; set; }

    /// <summary>Normalized form for collision detection (e.g., lowercase for case-insensitive matching).</summary>
    public string NormalizedForm => Component.ToLowerInvariant();
}
