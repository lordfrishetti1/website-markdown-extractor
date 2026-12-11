namespace WebsiteMarkdownExtractor.Discovery;

public enum PageClassificationKind
{
    Content,
    ErrorPage,
    Empty,
    Placeholder,
    RedirectOnly,
    ChromeOnly,
    Interstitial,
    Unknown
}

public enum PageDisposition
{
    Continue,
    Reject,
    NeedsReview,
    SkipLowConfidence
}

public enum PageConfidenceCategory
{
    High,
    Medium,
    Low,
    Rejected
}

public sealed record PageClassificationEvidence(
    string Category,
    string Signal,
    string Description);

public sealed class ErrorPageClassificationResult
{
    public string SourceRelativePath { get; }
    public PageClassificationKind Kind { get; }
    public PageDisposition Disposition { get; }
    public PageConfidenceCategory Confidence { get; }
    public string? RejectionReason { get; }
    public IReadOnlyList<PageClassificationEvidence> Evidence { get; }
    public IReadOnlyList<string> Diagnostics { get; }
    public string LowConfidenceAction { get; }

    public bool RequiresReview => Disposition == PageDisposition.NeedsReview;
    public bool IsRejected => Disposition == PageDisposition.Reject;

    internal ErrorPageClassificationResult(
        string sourceRelativePath,
        PageClassificationKind kind,
        PageDisposition disposition,
        PageConfidenceCategory confidence,
        string? rejectionReason,
        IReadOnlyList<PageClassificationEvidence> evidence,
        IReadOnlyList<string> diagnostics,
        string lowConfidenceAction)
    {
        SourceRelativePath = sourceRelativePath;
        Kind = kind;
        Disposition = disposition;
        Confidence = confidence;
        RejectionReason = rejectionReason;
        Evidence = evidence;
        Diagnostics = diagnostics;
        LowConfidenceAction = lowConfidenceAction;
    }
}
