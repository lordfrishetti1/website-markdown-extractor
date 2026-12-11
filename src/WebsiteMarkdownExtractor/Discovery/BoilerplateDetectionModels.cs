using AngleSharp.Dom;

namespace WebsiteMarkdownExtractor.Discovery;

public enum BoilerplateDisposition
{
    Exclude,
    Preserve,
    NeedsReview
}

public enum BoilerplateConfidenceCategory
{
    High,
    Medium,
    Low
}

public sealed record BoilerplateEvidence(string Signal, string Description);

public sealed record BoilerplateElementDecision(
    IElement Element,
    string ElementPath,
    BoilerplateDisposition Disposition,
    BoilerplateConfidenceCategory Confidence,
    bool RepeatedWithinTemplate,
    IReadOnlyList<BoilerplateEvidence> Evidence);

public sealed class BoilerplateDetectionResult
{
    public string WebsiteName { get; }
    public string SourceRelativePath { get; }
    public string? TemplateId { get; }
    public int PeerPageCount { get; }
    public IReadOnlyList<BoilerplateElementDecision> Decisions { get; }
    public IReadOnlyList<string> Diagnostics { get; }
    public bool RequiresReview { get; }
    public IReadOnlyList<IElement> ExcludedElements { get; }

    internal BoilerplateDetectionResult(
        string websiteName,
        string sourceRelativePath,
        string? templateId,
        int peerPageCount,
        IReadOnlyList<BoilerplateElementDecision> decisions,
        IReadOnlyList<string> diagnostics,
        bool requiresReview)
    {
        WebsiteName = websiteName;
        SourceRelativePath = sourceRelativePath;
        TemplateId = templateId;
        PeerPageCount = peerPageCount;
        Decisions = decisions;
        Diagnostics = diagnostics;
        RequiresReview = requiresReview;
        ExcludedElements = decisions
            .Where(decision => decision.Disposition == BoilerplateDisposition.Exclude)
            .Select(decision => decision.Element)
            .ToArray();
    }
}
