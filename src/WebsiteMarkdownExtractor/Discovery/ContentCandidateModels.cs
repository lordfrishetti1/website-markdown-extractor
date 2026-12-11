using AngleSharp.Dom;

namespace WebsiteMarkdownExtractor.Discovery;

public enum ContentCandidateSelectionSource
{
    None,
    ConfiguredSelector,
    DiscoveredTemplate,
    GenericFallback
}

public sealed record ContentCandidateSignal(
    string Name,
    string Description,
    double ScoreDelta);

public sealed record ScoredContentCandidate(
    IElement Element,
    string ElementPath,
    string? MatchedSelector,
    double Score,
    double Confidence,
    IReadOnlyList<string> PositiveEvidenceCategories,
    IReadOnlyList<ContentCandidateSignal> Evidence);

public sealed class ContentCandidateSelectionResult
{
    public IReadOnlyList<ScoredContentCandidate> Candidates { get; }
    public IReadOnlyList<ScoredContentCandidate> SelectedCandidates { get; }
    public ContentCandidateSelectionSource Source { get; }
    public double Confidence { get; }
    public bool NeedsReview { get; }
    public IReadOnlyList<string> Diagnostics { get; }

    internal ContentCandidateSelectionResult(
        IReadOnlyList<ScoredContentCandidate> candidates,
        IReadOnlyList<ScoredContentCandidate> selectedCandidates,
        ContentCandidateSelectionSource source,
        double confidence,
        bool needsReview,
        IReadOnlyList<string> diagnostics)
    {
        Candidates = candidates;
        SelectedCandidates = selectedCandidates;
        Source = source;
        Confidence = confidence;
        NeedsReview = needsReview;
        Diagnostics = diagnostics;
    }
}
