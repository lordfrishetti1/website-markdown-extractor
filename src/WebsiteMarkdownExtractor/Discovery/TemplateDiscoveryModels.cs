namespace WebsiteMarkdownExtractor.Discovery;

public sealed record HtmlPageStructureSummary(
    string SourceRelativePath,
    IReadOnlyList<string> ElementNames,
    IReadOnlyList<string> AncestorPaths,
    IReadOnlyList<string> StableIds,
    IReadOnlyList<string> StableClassTokens,
    IReadOnlyList<string> AriaRoles,
    IReadOnlyList<string> ChromeSignatures,
    IReadOnlyList<string> UnstableTokens,
    bool HasMain,
    bool HasArticle,
    bool HasMainRole,
    bool HasOpenGraphMetadata,
    bool HasStructuredMetadata,
    bool HasTables,
    int HeadingCount,
    int ParagraphCount,
    int VisibleTextLength,
    double LinkDensity);

public sealed record TemplateEvidence(
    string Category,
    string Feature,
    int SupportingPageCount);

public sealed class DiscoveredTemplate
{
    public string TemplateId { get; }
    public IReadOnlyList<string> PagePaths { get; }
    public double SimilarityConfidence { get; }
    public IReadOnlyList<TemplateEvidence> Evidence { get; }

    internal DiscoveredTemplate(
        string templateId,
        IReadOnlyList<string> pagePaths,
        double similarityConfidence,
        IReadOnlyList<TemplateEvidence> evidence)
    {
        TemplateId = templateId;
        PagePaths = pagePaths;
        SimilarityConfidence = similarityConfidence;
        Evidence = evidence;
    }
}

public sealed record TemplateDiscoveryDiagnostic(
    string? SourceRelativePath,
    string Message,
    bool IsError,
    bool RequiresReview);

public sealed class WebsiteTemplateDiscoveryResult
{
    public DiscoveredWebsite Website { get; }
    public IReadOnlyList<HtmlPageStructureSummary> PageSummaries { get; }
    public IReadOnlyList<DiscoveredTemplate> Templates { get; }
    public IReadOnlyList<string> UnmatchedPagePaths { get; }
    public IReadOnlyList<TemplateDiscoveryDiagnostic> Diagnostics { get; }
    public bool IsValid => Diagnostics.All(diagnostic => !diagnostic.IsError);

    internal WebsiteTemplateDiscoveryResult(
        DiscoveredWebsite website,
        IReadOnlyList<HtmlPageStructureSummary> pageSummaries,
        IReadOnlyList<DiscoveredTemplate> templates,
        IReadOnlyList<string> unmatchedPagePaths,
        IReadOnlyList<TemplateDiscoveryDiagnostic> diagnostics)
    {
        Website = website;
        PageSummaries = pageSummaries;
        Templates = templates;
        UnmatchedPagePaths = unmatchedPagePaths;
        Diagnostics = diagnostics;
    }
}
