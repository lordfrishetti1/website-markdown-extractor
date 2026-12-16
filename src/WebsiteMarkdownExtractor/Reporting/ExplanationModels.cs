using WebsiteMarkdownExtractor.Discovery;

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
    public IReadOnlyList<string> BoilerplateDecisions { get; init; } = Array.Empty<string>();
    public string? Author { get; init; }
    public string? PublicationDate { get; init; }
    public string? ModificationDate { get; init; }
    public string? OriginalDateText { get; init; }
    public string? Category { get; init; }
    public IReadOnlyList<string> TitleEvidence { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> MetadataEvidence { get; init; } = Array.Empty<string>();
    public string? DetectedLanguage { get; init; }
    public IReadOnlyList<string> MissingImages { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> AssetReferences { get; init; } = Array.Empty<string>();
    public string? ExactDuplicateGroupId { get; init; }
    public IReadOnlyList<string> NearDuplicateGroupIds { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> TableConversions { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> SanitizationDecisions { get; init; } = Array.Empty<string>();
    public bool OutputQualityValid { get; init; } = true;
    public bool OutputQualityRequiresReview { get; init; }
    public IReadOnlyList<string> OutputQualityDiagnostics { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ErrorPageEvidence { get; init; } = Array.Empty<string>();
    public string? ExtractionConfidence { get; init; }
    public string? ProposedOutputFilename { get; init; }
    public string? CollisionResolution { get; init; }
    public string? RerunState { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    public ConfidenceModelResult ConfidenceModel { get; init; } =
        ConfidenceModelFactory.Create(
            null,
            Discovery.ContentCandidateSelectionSource.None,
            Discovery.PageDispositionDecisionKind.NeedsReview);
    public string? DispositionReason { get; init; }
    public string? ProcessingState { get; init; }
}

public sealed record CandidateExplanation(
    string ElementPath,
    string? MatchedSelector,
    double Score,
    double Confidence,
    IReadOnlyList<string> Evidence);
