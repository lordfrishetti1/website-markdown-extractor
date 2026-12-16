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
    string Description)
{
    public string AltText { get; init; } = string.Empty;
    public string? TitleText { get; init; }
    public string? Caption { get; init; }
    public string? LinkTarget { get; init; }
    public bool IsNavigationLinked { get; init; }
    public string? NavigationEvidence { get; init; }

    public string ToDiagnosticString()
    {
        var details = new List<string>
        {
            $"{Status}:{OriginalReference}:{ResolvedReference ?? "(none)"}"
        };
        if (!string.IsNullOrWhiteSpace(AltText))
            details.Add($"alt={AltText}");
        if (!string.IsNullOrWhiteSpace(TitleText))
            details.Add($"title={TitleText}");
        if (!string.IsNullOrWhiteSpace(Caption))
            details.Add($"caption={Caption}");
        if (!string.IsNullOrWhiteSpace(LinkTarget))
            details.Add($"link={LinkTarget}");
        if (IsNavigationLinked)
            details.Add($"navigation-linked={NavigationEvidence ?? "confirmed"}");
        details.Add(Description);
        return string.Join("; ", details);
    }
}

public sealed class AssetResolutionContext
{
    public required string SourceRoot { get; init; }
    public required string SourceHtmlPath { get; init; }
}
