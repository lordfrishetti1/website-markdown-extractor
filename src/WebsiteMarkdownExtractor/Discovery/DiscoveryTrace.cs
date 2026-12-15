namespace WebsiteMarkdownExtractor.Discovery;

public static class CandidateStatus
{
    public const string Accepted = "accepted";
    public const string Rejected = "rejected";
    public const string Unresolved = "unresolved";
}

public sealed record EvidenceSummaryEntry(string Type, int Count, IReadOnlyList<string> Samples);

public sealed record CandidateReference(
    string Name,
    IReadOnlyList<string> SourceDirectories,
    IReadOnlyList<string> Hostnames);

public sealed record CandidateTraceEntry(
    string Name,
    IReadOnlyList<string> SourceDirectories,
    IReadOnlyList<string> Hostnames,
    IReadOnlyList<string> DiscoveryMethods,
    IReadOnlyList<EvidenceSummaryEntry> Evidence,
    double Confidence,
    bool IsAmbiguous,
    string Status,
    string Reason);

public sealed record BoundaryConflictEntry(
    CandidateReference First,
    CandidateReference Second,
    string OverlapType,
    string Evidence,
    bool Resolved,
    string? Resolution);

/// <summary>
/// Every candidate website considered during discovery (including those absorbed into another
/// website) and every boundary conflict detected, for persistent diagnostics.
/// </summary>
public sealed class DiscoveryTrace
{
    public static DiscoveryTrace Empty { get; } = new();

    public List<CandidateTraceEntry> Candidates { get; } = new();
    public List<BoundaryConflictEntry> Conflicts { get; } = new();
}

public static class OverlapTypes
{
    public const string NestedContentDirectory = "nested-content-directory";
    public const string HostnameAlias = "hostname-alias-of-same-website";
    public const string RelatedHostnames = "related-hostnames-same-root";
    public const string ParentChild = "parent-child";
    public const string SameRootDistinctHostnames = "same-root-distinct-hostnames";
    public const string SameRootDuplicateIdentity = "same-root-duplicate-identity";
}
