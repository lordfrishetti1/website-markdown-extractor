namespace WebsiteMarkdownExtractor.Reporting;

public sealed class PageExplanation
{
    public required string SourceRelativePath { get; init; }
    public required string Website { get; init; }
    public string? MatchedProfile { get; init; }
    public IReadOnlyList<string> MatchingRules { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ConfigurationPrecedence { get; init; } = Array.Empty<string>();
    public string? TemplateId { get; init; }
    public IReadOnlyList<string> WebsiteDiscoveryEvidence { get; init; } = Array.Empty<string>();
    public IReadOnlyList<CandidateExplanation> CandidateContentContainers { get; init; } = Array.Empty<CandidateExplanation>();
    public IReadOnlyList<string> SelectedContentContainers { get; init; } = Array.Empty<string>();
    public string? SelectedTitle { get; init; }
    public string? TitleSource { get; init; }
    public IReadOnlyList<string> ExcludedElements { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ErrorPageEvidence { get; init; } = Array.Empty<string>();
    public string? ExtractionConfidence { get; init; }
    public string? ProposedOutputFilename { get; init; }
    public string? CollisionResolution { get; init; }
    public string? RerunState { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
}

public sealed record CandidateExplanation(
    string ElementPath,
    string? MatchedSelector,
    double Score,
    double Confidence,
    IReadOnlyList<string> Evidence);
