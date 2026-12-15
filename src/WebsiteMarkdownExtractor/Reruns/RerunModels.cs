using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Reruns;

public enum RerunState
{
    NewSource,
    Unchanged,
    SourceChanged,
    OutputModified,
    BothChanged,
    SourceMissing,
    WebsiteMissing,
    DifferentProvenance,
    OutputMissing,
    OwnershipConflict,
    QualityRulesChanged
}

public enum RerunAction
{
    Extract,
    Skip,
    RequiresReview,
    Preserve
}

public sealed record RerunDecision(
    RerunState State,
    RerunAction Action,
    bool ShouldWrite,
    bool PreserveOutput,
    string ReportCode,
    string Reason);

public sealed record RerunInputs(
    bool SourceExists,
    string? CurrentSourceFingerprint,
    string? ManifestSourceFingerprint,
    string? ManifestOutputFingerprint,
    bool PreserveEstablishedNames,
    bool DeleteMissingOutputs,
    string RerunPolicy,
    string ModifiedOutputAction,
    string MissingSourceAction,
    OutputOwnershipStatus? OwnershipStatus,
    bool? OutputExists,
    string? ManifestVersion = null,
    bool QualityRulesChanged = false);
