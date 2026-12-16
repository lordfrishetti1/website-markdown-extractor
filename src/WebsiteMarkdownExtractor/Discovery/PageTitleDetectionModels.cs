namespace WebsiteMarkdownExtractor.Discovery;

public enum PageTitleSource
{
    None,
    ConfiguredPageRule,
    ConfiguredSelector,
    PrimaryDocumentH1,
    Metadata,
    OpenGraph,
    StructuredData,
    ArticleHeader,
    HtmlTitle,
    DirectoryName,
    SourceFileName
}

public enum TitleBrandingPosition
{
    Prefix,
    Suffix
}

public enum TitleBrandingEvidenceSource
{
    Configuration,
    CrossPageConsistency
}

public sealed record PageTitleEvidence(
    PageTitleSource Source,
    string? Value,
    string Description);

public sealed record TitleBrandingEvidence(
    string BrandText,
    TitleBrandingPosition Position,
    TitleBrandingEvidenceSource Source,
    int SupportingPageCount,
    int ComparedPageCount,
    string Description);

public sealed class PageTitleDetectionResult
{
    public string WebsiteName { get; }
    public string SourceRelativePath { get; }
    public string? Title { get; }
    public string? FilenameTitle { get; }
    public PageTitleSource Source { get; }
    public string? MatchedSelector { get; }
    public TitleBrandingEvidence? Branding { get; }
    public IReadOnlyList<PageTitleEvidence> Evidence { get; }
    public IReadOnlyList<string> Diagnostics { get; }
    public bool RequiresReview { get; }

    internal PageTitleDetectionResult(
        string websiteName,
        string sourceRelativePath,
        string? title,
        string? filenameTitle,
        PageTitleSource source,
        string? matchedSelector,
        TitleBrandingEvidence? branding,
        IReadOnlyList<PageTitleEvidence> evidence,
        IReadOnlyList<string> diagnostics,
        bool requiresReview)
    {
        WebsiteName = websiteName;
        SourceRelativePath = sourceRelativePath;
        Title = title;
        FilenameTitle = filenameTitle;
        Source = source;
        MatchedSelector = matchedSelector;
        Branding = branding;
        Evidence = evidence;
        Diagnostics = diagnostics;
        RequiresReview = requiresReview;
    }
}
