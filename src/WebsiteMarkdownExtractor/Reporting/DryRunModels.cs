using WebsiteMarkdownExtractor.Discovery;

namespace WebsiteMarkdownExtractor.Reporting;

public sealed class DryRunPageState
{
    public required string SourceSite { get; init; }
    public required string RelativeSourcePath { get; init; }
    public required string ProposedAction { get; init; }
    public required string FinalFilename { get; init; }
    public required string RelativeOutputPath { get; init; }
    public string? SourceFingerprintStatus { get; init; }
    public string? OutputModificationStatus { get; init; }
    public string? CollisionStatus { get; init; }
    public int MeaningfulCharacterCount { get; init; }
    public int MeaningfulWordCount { get; init; }
    public double? LinkDensity { get; init; }
    public double? Confidence { get; init; }
    public string? TemplateId { get; init; }
    public string? TitleSource { get; init; }
    public string? MatchedRuleProfile { get; init; }
    public string? ContentSelectorOrMethod { get; init; }
    public string? ErrorPageStatus { get; init; }
    public string? Author { get; init; }
    public string? PublicationDate { get; init; }
    public string? ModificationDate { get; init; }
    public string? OriginalDateText { get; init; }
    public string? Category { get; init; }
    public IReadOnlyList<string> TitleEvidence { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> MetadataEvidence { get; init; } = Array.Empty<string>();
    public string? DetectedLanguage { get; init; }
    public IReadOnlyList<string> SanitizationDecisions { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> TableConversions { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> BoilerplateDecisions { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> MissingImages { get; init; } = Array.Empty<string>();
    public string? ExactDuplicateGroupId { get; init; }
    public IReadOnlyList<string> NearDuplicateGroupIds { get; init; } = Array.Empty<string>();
    public bool OutputQualityValid { get; init; } = true;
    public bool OutputQualityRequiresReview { get; init; }
    public IReadOnlyList<string> OutputQualityDiagnostics { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    public ConfidenceModelResult ConfidenceModel { get; init; } =
        ConfidenceModelFactory.Create(
            null,
            Discovery.ContentCandidateSelectionSource.None,
            Discovery.PageDispositionDecisionKind.NeedsReview);
    public string? DispositionReason { get; init; }
    public string? ProcessingState { get; init; }
}

public sealed class DryRunState
{
    public required string StateVersion { get; init; }
    public required string ProcessingMode { get; init; }
    public required string SourceRoot { get; init; }
    public required string OutputRoot { get; init; }
    public required IReadOnlyList<DryRunPageState> Pages { get; init; }
    public required IReadOnlyDictionary<string, int> Totals { get; init; }
}
