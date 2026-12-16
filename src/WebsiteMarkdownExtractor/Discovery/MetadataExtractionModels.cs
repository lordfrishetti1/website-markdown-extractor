using AngleSharp.Dom;

namespace WebsiteMarkdownExtractor.Discovery;

public enum MetadataConfidenceCategory
{
    High,
    Medium,
    Low
}

public sealed record MetadataEvidence(
    string Category,
    string Signal,
    string Description,
    MetadataConfidenceCategory Confidence);

public sealed class AuthorDateMetadataResult
{
    public string? Author { get; init; }
    public string? PublicationDate { get; init; }
    public string? ModificationDate { get; init; }
    public string? Category { get; init; }
    public string? OriginalDateText { get; init; }
    public MetadataConfidenceCategory Confidence { get; init; }
    public bool RequiresReview { get; init; }
    public bool HasArticleHeaderConflict { get; init; }
    public bool CanSeparateHeaderMetadata { get; init; }
    public IReadOnlyList<MetadataEvidence> Evidence { get; init; } = Array.Empty<MetadataEvidence>();
}

public enum DetectedPrimaryLanguage
{
    Unknown,
    English,
    Greek,
    Hebrew,
    Arabic,
    Cyrillic,
    Cjk,
    Mixed
}

public sealed record LanguageEvidence(
    string Signal,
    string Description,
    double Weight);

public sealed class LanguageClassificationResult
{
    public DetectedPrimaryLanguage PrimaryLanguage { get; init; }
    public bool IsMixed { get; init; }
    public double Confidence { get; init; }
    public bool RequiresReview { get; init; }
    public IReadOnlyList<LanguageEvidence> Evidence { get; init; } = Array.Empty<LanguageEvidence>();
}
