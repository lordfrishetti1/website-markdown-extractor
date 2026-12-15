using WebsiteMarkdownExtractor.Reruns;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Reruns;

public sealed class RerunPlannerTests
{
    [Fact]
    public void NewSourceIsExtracted()
    {
        var decision = Plan(sourceExists: true, manifestSource: null, ownership: OutputOwnershipStatus.NewOutput);

        Assert.Equal(RerunState.NewSource, decision.State);
        Assert.Equal(RerunAction.Extract, decision.Action);
        Assert.True(decision.ShouldWrite);
        Assert.Equal("NEW", decision.ReportCode);
    }

    [Fact]
    public void UnchangedSourceAndOutputIsSkipped()
    {
        var decision = Plan(
            sourceExists: true,
            manifestSource: "same",
            currentSource: "same",
            ownership: OutputOwnershipStatus.OwnedAndMatched,
            outputExists: true);

        Assert.Equal(RerunState.Unchanged, decision.State);
        Assert.Equal(RerunAction.Skip, decision.Action);
        Assert.False(decision.ShouldWrite);
        Assert.True(decision.PreserveOutput);
        Assert.Equal("UNCHANGED", decision.ReportCode);
    }

    [Fact]
    public void ChangedSourceAndUnmodifiedOutputIsExtractedAndRetainsName()
    {
        var decision = Plan(
            sourceExists: true,
            manifestSource: "old",
            currentSource: "new",
            ownership: OutputOwnershipStatus.OwnedAndMatched,
            outputExists: true);

        Assert.Equal(RerunState.SourceChanged, decision.State);
        Assert.Equal(RerunAction.Extract, decision.Action);
        Assert.True(decision.ShouldWrite);
        Assert.Equal("SOURCE-CHANGED", decision.ReportCode);
    }

    [Fact]
    public void ModifiedOutputWithUnchangedSourceDefaultsToReview()
    {
        var decision = Plan(
            sourceExists: true,
            manifestSource: "same",
            currentSource: "same",
            ownership: OutputOwnershipStatus.OutputFingerprintMismatch,
            outputExists: true);

        Assert.Equal(RerunState.OutputModified, decision.State);
        Assert.Equal(RerunAction.RequiresReview, decision.Action);
        Assert.False(decision.ShouldWrite);
        Assert.True(decision.PreserveOutput);
        Assert.Equal("OUTPUT-MODIFIED", decision.ReportCode);
    }

    [Fact]
    public void ModifiedOutputWithChangedSourceReportsBothAndReviews()
    {
        var decision = Plan(
            sourceExists: true,
            manifestSource: "old",
            currentSource: "new",
            ownership: OutputOwnershipStatus.OutputFingerprintMismatch,
            outputExists: true);

        Assert.Equal(RerunState.BothChanged, decision.State);
        Assert.Equal(RerunAction.RequiresReview, decision.Action);
        Assert.False(decision.ShouldWrite);
        Assert.Equal("SOURCE-CHANGED OUTPUT-MODIFIED", decision.ReportCode);
    }

    [Theory]
    [InlineData("review", RerunAction.RequiresReview, false)]
    [InlineData("skip", RerunAction.Skip, false)]
    [InlineData("overwrite", RerunAction.Extract, true)]
    public void ModifiedOutputPolicyVariantsAreApplied(
        string modifiedAction,
        RerunAction expectedAction,
        bool shouldWrite)
    {
        var decision = Plan(
            sourceExists: true,
            manifestSource: "same",
            currentSource: "same",
            ownership: OutputOwnershipStatus.OutputFingerprintMismatch,
            outputExists: true,
            modifiedAction: modifiedAction);

        Assert.Equal(RerunState.OutputModified, decision.State);
        Assert.Equal(expectedAction, decision.Action);
        Assert.Equal(shouldWrite, decision.ShouldWrite);
    }

    [Fact]
    public void MissingSourceAlwaysPreservesExistingOutput()
    {
        var decision = Plan(
            sourceExists: false,
            manifestSource: "old",
            ownership: OutputOwnershipStatus.OwnedAndMatched,
            outputExists: true,
            missingAction: "preserve");

        Assert.Equal(RerunState.SourceMissing, decision.State);
        Assert.Equal(RerunAction.Preserve, decision.Action);
        Assert.False(decision.ShouldWrite);
        Assert.True(decision.PreserveOutput);
        Assert.Equal("SOURCE-MISSING", decision.ReportCode);
    }

    [Fact]
    public void MissingWebsiteStateIsRepresentableByMissingSourcePlan()
    {
        var decision = Plan(
            sourceExists: false,
            manifestSource: "old",
            ownership: null,
            outputExists: true);

        Assert.Equal(RerunState.SourceMissing, decision.State);
        Assert.Equal("SOURCE-MISSING", decision.ReportCode);
    }

    [Fact]
    public void DifferentProvenanceNeverWritesOrRenames()
    {
        var decision = Plan(
            sourceExists: true,
            manifestSource: "same",
            ownership: OutputOwnershipStatus.ProvenanceMismatch,
            outputExists: true,
            modifiedAction: "overwrite");

        Assert.Equal(RerunState.DifferentProvenance, decision.State);
        Assert.Equal(RerunAction.RequiresReview, decision.Action);
        Assert.False(decision.ShouldWrite);
        Assert.True(decision.PreserveOutput);
        Assert.Equal("PROVENANCE-CONFLICT", decision.ReportCode);
    }

    [Fact]
    public void MissingOutputIsRegeneratedWithoutDeletingAnything()
    {
        var decision = Plan(
            sourceExists: true,
            manifestSource: "same",
            currentSource: "same",
            ownership: null,
            outputExists: false);

        Assert.Equal(RerunState.OutputMissing, decision.State);
        Assert.Equal(RerunAction.Extract, decision.Action);
        Assert.True(decision.ShouldWrite);
        Assert.False(decision.PreserveOutput);
    }

    [Fact]
    public void DeleteMissingOutputsSettingCannotTriggerDeletion()
    {
        var decision = Plan(
            sourceExists: false,
            manifestSource: "old",
            ownership: OutputOwnershipStatus.OwnedAndMatched,
            outputExists: true,
            deleteMissingOutputs: true);

        Assert.True(decision.PreserveOutput);
        Assert.Equal(RerunAction.Preserve, decision.Action);
    }

    [Fact]
    public void EstablishedNamesAreNormalizedAndReturnedDeterministically()
    {
        var entries = new[]
        {
            new EstablishedRerunName("two/page.html", "Two"),
            new EstablishedRerunName(@"one\page.html", "One")
        };

        var names = new RerunPlanner().GetEstablishedNames(entries);

        Assert.Equal("Two", names["two/page.html"]);
        Assert.Equal("One", names["one/page.html"]);
    }

    [Fact]
    public void CorruptOwnershipStateRoutesToReview()
    {
        var decision = Plan(
            sourceExists: true,
            manifestSource: "same",
            ownership: OutputOwnershipStatus.FrontmatterMismatch,
            outputExists: true,
            modifiedAction: "overwrite");

        Assert.Equal(RerunState.OwnershipConflict, decision.State);
        Assert.Equal(RerunAction.RequiresReview, decision.Action);
        Assert.False(decision.ShouldWrite);
        Assert.Equal("OWNERSHIP-CONFLICT", decision.ReportCode);
    }

    [Fact]
    public void QualityRulesChangePreservesExistingOwnedOutputByDefault()
    {
        var decision = Plan(
            sourceExists: true,
            manifestSource: "same",
            ownership: OutputOwnershipStatus.OwnedAndMatched,
            outputExists: true,
            qualityRulesChanged: true);

        Assert.Equal(RerunState.QualityRulesChanged, decision.State);
        Assert.Equal(RerunAction.RequiresReview, decision.Action);
        Assert.False(decision.ShouldWrite);
        Assert.True(decision.PreserveOutput);
        Assert.Contains("QUALITY-RULES-CHANGED", decision.ReportCode);
    }

    [Fact]
    public void QualityRulesChangeAllowsMissingOutputRegeneration()
    {
        var decision = Plan(
            sourceExists: true,
            manifestSource: "same",
            ownership: null,
            outputExists: false,
            qualityRulesChanged: true);

        Assert.Equal(RerunState.QualityRulesChanged, decision.State);
        Assert.Equal(RerunAction.Extract, decision.Action);
        Assert.True(decision.ShouldWrite);
        Assert.False(decision.PreserveOutput);
    }

    private static RerunDecision Plan(
        bool sourceExists,
        string? manifestSource,
        string? currentSource = "same",
        OutputOwnershipStatus? ownership = null,
        bool? outputExists = null,
        string rerunPolicy = "changed",
        string modifiedAction = "review",
        string missingAction = "preserve",
        bool preserveNames = true,
        bool deleteMissingOutputs = false,
        bool qualityRulesChanged = false)
    {
        return new RerunPlanner().Plan(new RerunInputs(
            SourceExists: sourceExists,
            CurrentSourceFingerprint: currentSource,
            ManifestSourceFingerprint: manifestSource,
            ManifestOutputFingerprint: "manifest-output",
            PreserveEstablishedNames: preserveNames,
            DeleteMissingOutputs: deleteMissingOutputs,
            RerunPolicy: rerunPolicy,
            ModifiedOutputAction: modifiedAction,
            MissingSourceAction: missingAction,
            OwnershipStatus: ownership,
            OutputExists: outputExists,
            QualityRulesChanged: qualityRulesChanged));
    }
}
