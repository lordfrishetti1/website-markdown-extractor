namespace WebsiteMarkdownExtractor.Manifests;

public enum ManifestCompatibilityStatus
{
    Current,
    V10Compatible,
    UpgradePreserve,
    Unsupported
}

public sealed record ManifestMigrationResult(
    ManifestCompatibilityStatus Status,
    bool RequiresReview,
    bool PreserveExistingOutput,
    IReadOnlyList<string> Diagnostics);
