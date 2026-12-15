namespace WebsiteMarkdownExtractor.Markdown;

public enum AssetReferenceStatus
{
    LocalFound,
    LocalMissing,
    RemoteReference,
    Malformed,
    Decorative,
    Unsafe
}

public sealed record AssetReferenceEvidence(
    string OriginalReference,
    string? ResolvedReference,
    AssetReferenceStatus Status,
    string Description);

public sealed class AssetResolutionContext
{
    public required string SourceRoot { get; init; }
    public required string SourceHtmlPath { get; init; }
}
