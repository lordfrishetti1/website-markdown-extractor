using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Reruns;

public sealed class RerunPlanner
{
    public RerunDecision Plan(RerunInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);

        if (!inputs.SourceExists)
        {
            if (string.Equals(inputs.MissingSourceAction, "preserve", StringComparison.OrdinalIgnoreCase))
            {
                return new RerunDecision(
                    RerunState.SourceMissing,
                    RerunAction.Preserve,
                    false,
                    true,
                    "SOURCE-MISSING",
                    "The source is missing; existing output is preserved.");
            }

            return new RerunDecision(
                RerunState.SourceMissing,
                RerunAction.Preserve,
                false,
                true,
                "SOURCE-MISSING",
                "Missing-source output is always preserved.");
        }

        if (inputs.OwnershipStatus is OutputOwnershipStatus.ProvenanceMismatch or
                                   OutputOwnershipStatus.ManifestMismatch or
                                   OutputOwnershipStatus.FrontmatterMismatch)
        {
            var state = inputs.OwnershipStatus == OutputOwnershipStatus.ProvenanceMismatch
                ? RerunState.DifferentProvenance
                : RerunState.OwnershipConflict;

            return new RerunDecision(
                state,
                RerunAction.RequiresReview,
                false,
                true,
                state == RerunState.DifferentProvenance
                    ? "PROVENANCE-CONFLICT"
                    : "OWNERSHIP-CONFLICT",
                "Existing output ownership or provenance is unsafe to replace.");
        }

        if (inputs.QualityRulesChanged)
        {
            if (inputs.OutputExists is false)
            {
                return new RerunDecision(
                    RerunState.QualityRulesChanged,
                    RerunAction.Extract,
                    true,
                    false,
                    "QUALITY-RULES-CHANGED OUTPUT-MISSING",
                    "The source output is missing; v1.1 quality rules may regenerate it through normal validation.");
            }

            if (inputs.OwnershipStatus is not OutputOwnershipStatus.OwnedAndMatched)
            {
                return new RerunDecision(
                    RerunState.QualityRulesChanged,
                    RerunAction.RequiresReview,
                    false,
                    true,
                    "QUALITY-RULES-CHANGED OWNERSHIP-UNCERTAIN",
                    "New quality rules changed, but existing output ownership is uncertain; existing output is preserved.");
            }

            return new RerunDecision(
                RerunState.QualityRulesChanged,
                RerunAction.RequiresReview,
                false,
                true,
                "QUALITY-RULES-CHANGED",
                "Existing output may no longer satisfy v1.1 quality rules; replacement requires review.");
        }

        var sourceFingerprint = inputs.CurrentSourceFingerprint?.Trim();
        var manifestFingerprint = inputs.ManifestSourceFingerprint?.Trim();

        if (string.IsNullOrEmpty(manifestFingerprint))
        {
            return NewSourceDecision(inputs);
        }

        if (inputs.OutputExists is false)
        {
            return new RerunDecision(
                RerunState.OutputMissing,
                RerunAction.Extract,
                true,
                false,
                "OUTPUT-MISSING",
                "The established source exists but its output is missing; extracting it again.");
        }

        var sourceChanged = !string.IsNullOrEmpty(sourceFingerprint) &&
                            !string.Equals(sourceFingerprint, manifestFingerprint, StringComparison.OrdinalIgnoreCase);

        var outputModified = inputs.OwnershipStatus is
            OutputOwnershipStatus.OutputFingerprintMismatch or
            OutputOwnershipStatus.ExpectedPathMismatch;

        if (!sourceChanged && !outputModified)
        {
            return new RerunDecision(
                RerunState.Unchanged,
                RerunAction.Skip,
                false,
                true,
                "UNCHANGED",
                "Source and output fingerprints match; no regeneration is needed.");
        }

        if (outputModified)
        {
            var bothChanged = sourceChanged;
            var modifiedAction = (inputs.ModifiedOutputAction ?? "review").Trim().ToLowerInvariant();

            if (modifiedAction == "overwrite")
            {
                return new RerunDecision(
                    bothChanged ? RerunState.BothChanged : RerunState.OutputModified,
                    RerunAction.Extract,
                    true,
                    false,
                    bothChanged ? "SOURCE-CHANGED OUTPUT-MODIFIED" : "OUTPUT-MODIFIED",
                    "The explicit overwrite policy allows replacement of the owned modified output.");
            }

            if (modifiedAction == "skip")
            {
                return new RerunDecision(
                    bothChanged ? RerunState.BothChanged : RerunState.OutputModified,
                    RerunAction.Skip,
                    false,
                    true,
                    bothChanged ? "SOURCE-CHANGED OUTPUT-MODIFIED" : "OUTPUT-MODIFIED",
                    "The explicit skip policy preserves the modified output.");
            }

            return new RerunDecision(
                bothChanged ? RerunState.BothChanged : RerunState.OutputModified,
                RerunAction.RequiresReview,
                false,
                true,
                bothChanged ? "SOURCE-CHANGED OUTPUT-MODIFIED" : "OUTPUT-MODIFIED",
                "Human-modified output requires review and will not be overwritten automatically.");
        }

        if (sourceChanged)
        {
            if (!string.Equals(inputs.RerunPolicy, "changed", StringComparison.OrdinalIgnoreCase))
            {
                return new RerunDecision(
                    RerunState.SourceChanged,
                    RerunAction.Skip,
                    false,
                    true,
                    "SOURCE-CHANGED",
                    "The configured rerun policy does not permit changed-source extraction.");
            }

            return new RerunDecision(
                RerunState.SourceChanged,
                RerunAction.Extract,
                true,
                false,
                "SOURCE-CHANGED",
                "The source changed and the owned output remains unmodified.");
        }

        return NewSourceDecision(inputs);
    }

    private static RerunDecision NewSourceDecision(RerunInputs inputs)
    {
        return new RerunDecision(
            RerunState.NewSource,
            RerunAction.Extract,
            true,
            false,
            "NEW",
            "No prior manifest entry exists for this source.");
    }

    public IReadOnlyDictionary<string, string> GetEstablishedNames(
        IEnumerable<EstablishedRerunName>? entries)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (entries is null)
            return names;

        foreach (var entry in entries
                     .Where(entry => !string.IsNullOrWhiteSpace(entry.SourceHtml) &&
                                     !string.IsNullOrWhiteSpace(entry.FinalFilename))
                     .OrderBy(entry => entry.SourceHtml, StringComparer.Ordinal))
        {
            names[entry.SourceHtml.Replace('\\', '/').TrimStart('/')] = entry.FinalFilename.Trim();
        }

        return names;
    }
}

public sealed record EstablishedRerunName(
    string SourceHtml,
    string FinalFilename);
