using WebsiteMarkdownExtractor.Manifests;

namespace WebsiteMarkdownExtractor.Tests.Manifests;

public sealed class ManifestMigrationTests
{
    [Fact]
    public void V10ManifestRemainsCompatibleAndAdditive()
    {
        var manifest = CreateManifest("1.0");
        var result = new ManifestMigrationService().Assess(
            manifest,
            outputExists: true,
            outputModified: false,
            sourceChanged: false);

        Assert.Equal(ManifestCompatibilityStatus.V10Compatible, result.Status);
        Assert.False(result.RequiresReview);
        Assert.False(result.PreserveExistingOutput);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Contains("v1.0", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void V10ManifestPreservesHumanModifiedOutput()
    {
        var manifest = CreateManifest("1.0");
        var result = new ManifestMigrationService().Assess(
            manifest,
            outputExists: true,
            outputModified: true,
            sourceChanged: true);

        Assert.Equal(ManifestCompatibilityStatus.UpgradePreserve, result.Status);
        Assert.True(result.RequiresReview);
        Assert.True(result.PreserveExistingOutput);
    }

    [Fact]
    public void UnsupportedManifestIsPreserveOnly()
    {
        var result = new ManifestMigrationService().Assess(
            CreateManifest("2.0"),
            outputExists: true,
            outputModified: false,
            sourceChanged: false);

        Assert.Equal(ManifestCompatibilityStatus.Unsupported, result.Status);
        Assert.True(result.RequiresReview);
        Assert.True(result.PreserveExistingOutput);
    }

    [Fact]
    public void MissingManifestIsNewCompatibleRun()
    {
        var result = new ManifestMigrationService().Assess(
            null,
            outputExists: false,
            outputModified: false,
            sourceChanged: false);

        Assert.Equal(ManifestCompatibilityStatus.Current, result.Status);
        Assert.False(result.RequiresReview);
        Assert.False(result.PreserveExistingOutput);
    }

    [Fact]
    public void ApplyingV11MigrationKeepsV10PageRecordsAndAddsVersion()
    {
        var manifest = CreateManifest("1.0");
        var originalPage = manifest.Pages.Single();

        new ManifestMigrationService().ApplyV11MigrationFields(
            manifest,
            new[] { "Migrated from v1.0 without deleting established output." });

        Assert.Equal("1.1", manifest.ManifestVersion);
        Assert.Equal("1.1", manifest.ExtractorVersion);
        Assert.Single(manifest.Pages);
        Assert.Equal(originalPage.SourceHtml, manifest.Pages[0].SourceHtml);
        Assert.Contains(manifest.Warnings, warning =>
            warning.Contains("Migrated", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void V10RoundTripPreservesExistingPageAndFingerprintFields()
    {
        var manifest = CreateManifest("1.0");
        var json = ManifestSerializer.SerializePerSiteManifest(manifest);
        var restored = ManifestSerializer.DeserializePerSiteManifest(json);

        Assert.NotNull(restored);
        Assert.Equal("1.0", restored.ManifestVersion);
        Assert.Equal(manifest.Pages[0].SourceHtml, restored.Pages[0].SourceHtml);
        Assert.Equal(manifest.Pages[0].OutputFingerprint, restored.Pages[0].OutputFingerprint);
    }

    private static PerSiteManifest CreateManifest(string version) =>
        new()
        {
            ManifestVersion = version,
            ExtractorVersion = version,
            SourceSite = "church.example",
            OutputDirectory = "church.example",
            Pages = new[]
            {
                new PerSiteManifestPageEntry
                {
                    SourceSite = "church.example",
                    SourceHtml = "article.html",
                    SanitizedBaseName = "article",
                    FinalFilename = "article",
                    RelativeOutputPath = "church.example/article.md",
                    SourceFingerprint = new string('a', 64),
                    OutputFingerprint = new string('b', 64),
                    Status = ProcessingStatus.Success
                }
            },
            TotalDiscoveredFiles = 1,
            TotalSuccessfulFiles = 1,
            TotalSkippedFiles = 0,
            TotalFailedFiles = 0,
            Status = ProcessingStatus.Success
        };
}
