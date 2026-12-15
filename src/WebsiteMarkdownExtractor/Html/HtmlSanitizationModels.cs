namespace WebsiteMarkdownExtractor.Html;

public sealed record HtmlSanitizationDecision(
    string Category,
    string Signal,
    string Description);

public sealed class HtmlSanitizationResult
{
    public int RemovedElementCount { get; init; }
    public int RemovedAttributeCount { get; init; }
    public int RemovedUnsafeUrlCount { get; init; }
    public int PreservedFallbackTextCount { get; init; }
    public IReadOnlyList<HtmlSanitizationDecision> Decisions { get; init; } =
        Array.Empty<HtmlSanitizationDecision>();
}
