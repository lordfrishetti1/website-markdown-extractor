namespace WebsiteMarkdownExtractor.Reporting;

public sealed record OutputQualityDiagnostic(
    string Category,
    string Signal,
    string Description,
    bool IsError);

public sealed class OutputQualityResult
{
    public bool IsValid { get; init; }
    public bool RequiresReview { get; init; }
    public IReadOnlyList<OutputQualityDiagnostic> Diagnostics { get; init; } =
        Array.Empty<OutputQualityDiagnostic>();
}
