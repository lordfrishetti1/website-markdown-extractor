namespace WebsiteMarkdownExtractor.Manifests;

public sealed class ManifestMigrationService
{
    public const string V10ManifestVersion = "1.0";
    public const string V11ManifestVersion = "1.1";

    public ManifestMigrationResult Assess(
        PerSiteManifest? manifest,
        bool outputExists,
        bool outputModified,
        bool sourceChanged)
    {
        if (manifest is null)
        {
            return new ManifestMigrationResult(
                ManifestCompatibilityStatus.Current,
                false,
                false,
                Array.Empty<string>());
        }

        var diagnostics = new List<string>();
        var version = manifest.ManifestVersion?.Trim();
        if (string.IsNullOrWhiteSpace(version))
        {
            diagnostics.Add("Manifest has no manifestVersion; it requires review before migration.");
            return new ManifestMigrationResult(
                ManifestCompatibilityStatus.Unsupported,
                true,
                true,
                diagnostics);
        }

        if (string.Equals(version, V10ManifestVersion, StringComparison.OrdinalIgnoreCase))
        {
            diagnostics.Add("Manifest is a compatible v1.0 record and remains supported additively.");
            if (outputExists && outputModified)
            {
                diagnostics.Add("Existing v1.0 output is human-modified or ownership-uncertain; it will be preserved.");
                return new ManifestMigrationResult(
                    ManifestCompatibilityStatus.UpgradePreserve,
                    true,
                    true,
                    diagnostics);
            }
            if (sourceChanged)
            {
                diagnostics.Add("v1.0 source changed; v1.1 quality rules may upgrade output only through normal rerun ownership checks.");
            }
            return new ManifestMigrationResult(
                ManifestCompatibilityStatus.V10Compatible,
                false,
                false,
                diagnostics);
        }

        if (string.Equals(version, V11ManifestVersion, StringComparison.OrdinalIgnoreCase) ||
            version.StartsWith("1.", StringComparison.Ordinal))
        {
            if (outputExists && outputModified)
            {
                diagnostics.Add("Existing output is modified or ownership-uncertain; it will be preserved.");
                return new ManifestMigrationResult(
                    ManifestCompatibilityStatus.UpgradePreserve,
                    true,
                    true,
                    diagnostics);
            }
            return new ManifestMigrationResult(
                ManifestCompatibilityStatus.Current,
                false,
                false,
                diagnostics);
        }

        diagnostics.Add($"Manifest version '{version}' is unsupported by this extractor.");
        return new ManifestMigrationResult(
            ManifestCompatibilityStatus.Unsupported,
            true,
            true,
            diagnostics);
    }

    public void ApplyV11MigrationFields(
        PerSiteManifest manifest,
        IReadOnlyList<string>? qualityWarnings = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        manifest.ManifestVersion = V11ManifestVersion;
        manifest.ExtractorVersion = V11ManifestVersion;
        var warnings = manifest.Warnings
            .Concat(qualityWarnings ?? Array.Empty<string>())
            .Where(warning => !string.IsNullOrWhiteSpace(warning))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        manifest.Warnings = warnings;
    }
}
