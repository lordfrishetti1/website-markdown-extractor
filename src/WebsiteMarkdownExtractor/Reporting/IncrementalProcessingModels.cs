namespace WebsiteMarkdownExtractor.Reporting;

public sealed record IncrementalPageState(
    string SourceSite,
    string SourceRelativePath,
    string SourceFingerprint,
    string? OutputFingerprint,
    string Status,
    bool PreserveOutput);

public sealed class IncrementalProcessingCheckpoint
{
    public required string CheckpointVersion { get; init; }
    public required IReadOnlyList<IncrementalPageState> Pages { get; init; }
}
