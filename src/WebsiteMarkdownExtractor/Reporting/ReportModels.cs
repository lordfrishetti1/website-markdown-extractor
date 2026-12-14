namespace WebsiteMarkdownExtractor.Reporting;

public sealed class PageReportEntry
{
    public required string SourceSite { get; init; }
    public required string RelativeSourcePath { get; init; }
    public required string Status { get; init; }
    public string? DetectedTitle { get; init; }
    public string? TitleSource { get; init; }
    public string? TemplateId { get; init; }
    public string? MatchedRuleProfile { get; init; }
    public string? ContentSelectorOrMethod { get; init; }
    public int MeaningfulCharacterCount { get; init; }
    public int MeaningfulWordCount { get; init; }
    public double? LinkDensity { get; init; }
    public double? Confidence { get; init; }
    public string? PreferredFilename { get; init; }
    public string? FinalFilename { get; init; }
    public string? CollisionStatus { get; init; }
    public string? ErrorPageStatus { get; init; }
    public string? SourceFingerprintStatus { get; init; }
    public string? OutputModificationStatus { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    public string? FailureDetails { get; init; }
}

public sealed class ConversionReport
{
    public required string ReportVersion { get; init; }
    public required string ProcessingMode { get; init; }
    public required string SourceSite { get; init; }
    public required string OutputDirectory { get; init; }
    public required IReadOnlyList<PageReportEntry> Pages { get; init; }
    public required IReadOnlyDictionary<string, int> Totals { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ReportReferences { get; init; } = Array.Empty<string>();
}

public sealed class CollectionReport
{
    public required string ReportVersion { get; init; }
    public required string ProcessingMode { get; init; }
    public required IReadOnlyList<string> Websites { get; init; }
    public required IReadOnlyList<PageReportEntry> Pages { get; init; }
    public required IReadOnlyDictionary<string, int> Totals { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ReportReferences { get; init; } = Array.Empty<string>();
}
