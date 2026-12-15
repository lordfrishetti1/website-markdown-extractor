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
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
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
