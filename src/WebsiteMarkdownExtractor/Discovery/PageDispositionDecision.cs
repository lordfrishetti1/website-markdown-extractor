namespace WebsiteMarkdownExtractor.Discovery;

public enum PageDispositionDecisionKind
{
    Ready,
    NeedsReview,
    Rejected,
    Skipped
}

public sealed record PageDispositionDecision(
    PageDispositionDecisionKind Kind,
    string ReportStatus,
    string Reason)
{
    public bool RequiresReview => Kind == PageDispositionDecisionKind.NeedsReview;
    public bool IsRejected => Kind == PageDispositionDecisionKind.Rejected;
}

public sealed class PageDispositionDecisionService
{
    public PageDispositionDecision Decide(
        ContentCandidateSelectionResult candidates,
        ErrorPageClassificationResult classification)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(classification);

        if (classification.IsRejected)
        {
            return new PageDispositionDecision(
                PageDispositionDecisionKind.Rejected,
                $"rejected-{classification.Kind}",
                classification.RejectionReason ?? $"Page was rejected as {classification.Kind}.");
        }

        if (candidates.NeedsReview)
        {
            if (classification.LowConfidenceAction.Equals("skip", StringComparison.OrdinalIgnoreCase))
            {
                return new PageDispositionDecision(
                    PageDispositionDecisionKind.Skipped,
                    "skipped-low-confidence",
                    "Low-confidence content candidate is configured to be skipped.");
            }

            return new PageDispositionDecision(
                PageDispositionDecisionKind.NeedsReview,
                "needs-review",
                "Content candidate selection is inconclusive.");
        }

        if (candidates.SelectedCandidates.Count > 0)
        {
            if (classification.Kind == PageClassificationKind.Unknown ||
                (classification.RequiresReview &&
                 classification.Kind != PageClassificationKind.Content))
            {
                return new PageDispositionDecision(
                    PageDispositionDecisionKind.NeedsReview,
                    "needs-review",
                    "Classification is inconclusive despite an available content candidate.");
            }

            return new PageDispositionDecision(
                PageDispositionDecisionKind.Ready,
                "ready",
                "A content candidate was selected and no decisive error or rejection signal was found.");
        }

        if (classification.Kind == PageClassificationKind.Unknown ||
            classification.RequiresReview ||
            classification.Confidence == PageConfidenceCategory.Low)
        {
            if (classification.LowConfidenceAction.Equals("skip", StringComparison.OrdinalIgnoreCase))
            {
                return new PageDispositionDecision(
                    PageDispositionDecisionKind.Skipped,
                    "skipped-low-confidence",
                    "Insufficient content is configured to be skipped.");
            }

            return new PageDispositionDecision(
                PageDispositionDecisionKind.NeedsReview,
                "needs-review",
                "Insufficient or inconclusive content requires review.");
        }

        return new PageDispositionDecision(
            PageDispositionDecisionKind.Ready,
            "ready",
            "No candidate or rejection signal requires review.");
    }

    public PageDispositionDecision Decide(
        ContentCandidateSelectionResult candidates,
        ErrorPageClassificationResult classification,
        LanguageClassificationResult language,
        string languageFilter)
    {
        var baseDisposition = Decide(candidates, classification);
        if (!string.Equals(languageFilter, "english-only", StringComparison.OrdinalIgnoreCase))
        {
            return baseDisposition;
        }

        if (language.PrimaryLanguage == DetectedPrimaryLanguage.English)
        {
            return baseDisposition;
        }

        if (language.PrimaryLanguage == DetectedPrimaryLanguage.Unknown ||
            language.RequiresReview)
        {
            return baseDisposition.Kind == PageDispositionDecisionKind.Ready
                ? new PageDispositionDecision(
                    PageDispositionDecisionKind.NeedsReview,
                    "needs-review-language",
                    "Language classification is uncertain under the English-only extraction policy.")
                : baseDisposition;
        }

        if (baseDisposition.Kind == PageDispositionDecisionKind.Rejected ||
            baseDisposition.Kind == PageDispositionDecisionKind.Skipped)
        {
            return baseDisposition;
        }

        return new PageDispositionDecision(
            PageDispositionDecisionKind.Skipped,
            "skipped-language-policy",
            $"Page primary language '{language.PrimaryLanguage}' is excluded by the English-only policy.");
    }
}
