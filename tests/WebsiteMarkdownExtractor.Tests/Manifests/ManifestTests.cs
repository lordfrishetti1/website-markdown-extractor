using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using WebsiteMarkdownExtractor.Manifests;

namespace WebsiteMarkdownExtractor.Tests.Manifests;

public class ManifestModelsTests
{
    [Fact]
    public void PerSiteManifestPageEntry_SetsAllProperties()
    {
        var entry = new PerSiteManifestPageEntry
        {
            SourceSite = "https://example.com",
            SourceHtml = "/article.html",
            SanitizedBaseName = "article",
            FinalFilename = "article",
            RelativeOutputPath = "article.md",
            SourceFingerprint = "abc123",
            OutputFingerprint = "def456",
            ExtractionConfidence = 0.95,
            Status = ProcessingStatus.Success
        };

        Assert.Equal("https://example.com", entry.SourceSite);
        Assert.Equal("/article.html", entry.SourceHtml);
        Assert.Equal("article", entry.FinalFilename);
        Assert.Equal("abc123", entry.SourceFingerprint);
        Assert.Equal("def456", entry.OutputFingerprint);
        Assert.Equal(0.95, entry.ExtractionConfidence);
        Assert.Equal(ProcessingStatus.Success, entry.Status);
    }

    [Fact]
    public void PerSiteManifest_TracksPageEntries()
    {
        var page1 = new PerSiteManifestPageEntry 
        { 
            SourceSite = "site1", 
            SourceHtml = "/p1.html", 
            SanitizedBaseName = "p1",
            FinalFilename = "p1",
            RelativeOutputPath = "p1.md",
            Status = ProcessingStatus.Success
        };
        var page2 = new PerSiteManifestPageEntry 
        { 
            SourceSite = "site1", 
            SourceHtml = "/p2.html", 
            SanitizedBaseName = "p2",
            FinalFilename = "p2",
            RelativeOutputPath = "p2.md",
            Status = ProcessingStatus.Success
        };

        var manifest = new PerSiteManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceSite = "site1",
            OutputDirectory = "/output",
            Pages = new List<PerSiteManifestPageEntry> { page1, page2 },
            TotalDiscoveredFiles = 2,
            TotalSuccessfulFiles = 2,
            TotalSkippedFiles = 0,
            TotalFailedFiles = 0,
            Status = ProcessingStatus.Success
        };

        Assert.Equal(2, manifest.Pages.Count);
        Assert.Equal(2, manifest.TotalDiscoveredFiles);
        Assert.Equal(ProcessingStatus.Success, manifest.Status);
    }

    [Fact]
    public void PerSiteManifest_AllowsNullOptionalFields()
    {
        var manifest = new PerSiteManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceSite = "site1",
            OutputDirectory = "/output",
            Pages = new List<PerSiteManifestPageEntry>(),
            TotalDiscoveredFiles = 0,
            TotalSuccessfulFiles = 0,
            Status = ProcessingStatus.Pending,
            ConfigurationFingerprint = null,
            CreatedAt = null
        };

        Assert.Null(manifest.ConfigurationFingerprint);
        Assert.Null(manifest.CreatedAt);
    }

    [Fact]
    public void CollectionManifestWebsiteEntry_SetsAllProperties()
    {
        var entry = new CollectionManifestWebsiteEntry
        {
            SourceSite = "https://example.com",
            OutputDirectory = "example-com",
            DiscoveredFiles = 10,
            ProcessedFiles = 9,
            GeneratedMarkdownFiles = 9,
            Status = ProcessingStatus.Success,
            DiscoveryConfidence = 0.95
        };

        Assert.Equal("https://example.com", entry.SourceSite);
        Assert.Equal(10, entry.DiscoveredFiles);
        Assert.Equal(ProcessingStatus.Success, entry.Status);
        Assert.Equal(0.95, entry.DiscoveryConfidence);
    }

    [Fact]
    public void CollectionManifest_AggregatesWebsites()
    {
        var website1 = new CollectionManifestWebsiteEntry 
        { 
            SourceSite = "site1", 
            OutputDirectory = "site1-out",
            DiscoveredFiles = 10, 
            ProcessedFiles = 10,
            GeneratedMarkdownFiles = 10,
            Status = ProcessingStatus.Success 
        };
        var website2 = new CollectionManifestWebsiteEntry 
        { 
            SourceSite = "site2", 
            OutputDirectory = "site2-out",
            DiscoveredFiles = 5, 
            ProcessedFiles = 5,
            GeneratedMarkdownFiles = 5,
            Status = ProcessingStatus.Success 
        };

        var manifest = new CollectionManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceRoot = "/source",
            OutputRoot = "/output",
            Websites = new List<CollectionManifestWebsiteEntry> { website1, website2 },
            TotalWebsitesDiscovered = 2,
            TotalWebsitesProcessed = 2,
            TotalDiscoveredFiles = 15,
            TotalProcessedFiles = 15,
            TotalGeneratedMarkdownFiles = 15,
            Status = ProcessingStatus.Success
        };

        Assert.Equal(2, manifest.Websites.Count);
        Assert.Equal(15, manifest.TotalProcessedFiles);
        Assert.Equal(ProcessingStatus.Success, manifest.Status);
    }

    [Fact]
    public void ProcessingStatus_HasAllRequiredValues()
    {
        var statuses = new[] { ProcessingStatus.Pending, ProcessingStatus.Success, ProcessingStatus.Skipped, ProcessingStatus.Failed, ProcessingStatus.RequiresReview };
        Assert.Equal(5, statuses.Length);
    }
}

public class ManifestSerializerTests
{
    [Fact]
    public void SerializePerSiteManifest_ProducesValidJson()
    {
        var page = new PerSiteManifestPageEntry
        {
            SourceSite = "https://example.com",
            SourceHtml = "/article.html",
            SanitizedBaseName = "article",
            FinalFilename = "article",
            RelativeOutputPath = "article.md",
            SourceFingerprint = "abc123",
            OutputFingerprint = "def456",
            ExtractionConfidence = 0.95,
            Status = ProcessingStatus.Success
        };

        var manifest = new PerSiteManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceSite = "https://example.com",
            OutputDirectory = "/output",
            Pages = new List<PerSiteManifestPageEntry> { page },
            TotalDiscoveredFiles = 1,
            TotalSuccessfulFiles = 1,
            Status = ProcessingStatus.Success
        };

        var json = ManifestSerializer.SerializePerSiteManifest(manifest);

        Assert.NotEmpty(json);
        Assert.Contains("\"source_site\"", json);
        Assert.Contains("\"source_html\"", json);
        Assert.Contains("\"final_filename\"", json);
        Assert.Contains("\"source_fingerprint\"", json);
        Assert.Contains("\"output_fingerprint\"", json);
        Assert.Contains("\"success\"", json);
    }

    [Fact]
    public void SerializePerSiteManifest_UsesSnakeCaseNaming()
    {
        var manifest = new PerSiteManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceSite = "site1",
            OutputDirectory = "/output",
            Pages = new List<PerSiteManifestPageEntry>(),
            TotalDiscoveredFiles = 0,
            TotalSuccessfulFiles = 0,
            TotalSkippedFiles = 0,
            TotalFailedFiles = 0,
            Status = ProcessingStatus.Pending
        };

        var json = ManifestSerializer.SerializePerSiteManifest(manifest);

        Assert.Contains("\"total_successful_files\"", json);
        Assert.Contains("\"total_skipped_files\"", json);
        Assert.Contains("\"total_failed_files\"", json);
        Assert.DoesNotContain("TotalSuccessfulFiles", json);
    }

    [Fact]
    public void SerializePerSiteManifest_OmitsNullFields()
    {
        var manifest = new PerSiteManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceSite = "site1",
            OutputDirectory = "/output",
            Pages = new List<PerSiteManifestPageEntry>(),
            TotalDiscoveredFiles = 0,
            TotalSuccessfulFiles = 0,
            Status = ProcessingStatus.Pending,
            ConfigurationFingerprint = null,
            CreatedAt = null
        };

        var json = ManifestSerializer.SerializePerSiteManifest(manifest);

        Assert.DoesNotContain("configuration_fingerprint", json);
        Assert.DoesNotContain("created_at", json);
    }

    [Fact]
    public void SerializePerSiteManifest_IncludesNonNullFields()
    {
        var manifest = new PerSiteManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceSite = "site1",
            OutputDirectory = "/output",
            Pages = new List<PerSiteManifestPageEntry>(),
            TotalDiscoveredFiles = 0,
            TotalSuccessfulFiles = 0,
            Status = ProcessingStatus.Success,
            ConfigurationFingerprint = "fp-123",
            CreatedAt = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Utc)
        };

        var json = ManifestSerializer.SerializePerSiteManifest(manifest);

        Assert.Contains("\"configuration_fingerprint\"", json);
        Assert.Contains("created_at", json);
    }

    [Fact]
    public void SerializeCollectionManifest_ProducesValidJson()
    {
        var website = new CollectionManifestWebsiteEntry
        {
            SourceSite = "https://example.com",
            OutputDirectory = "example-com",
            DiscoveredFiles = 10,
            ProcessedFiles = 10,
            GeneratedMarkdownFiles = 10,
            Status = ProcessingStatus.Success
        };

        var manifest = new CollectionManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceRoot = "/source",
            OutputRoot = "/output",
            Websites = new List<CollectionManifestWebsiteEntry> { website },
            TotalWebsitesDiscovered = 1,
            TotalWebsitesProcessed = 1,
            TotalDiscoveredFiles = 10,
            TotalProcessedFiles = 10,
            TotalGeneratedMarkdownFiles = 10,
            Status = ProcessingStatus.Success
        };

        var json = ManifestSerializer.SerializeCollectionManifest(manifest);

        Assert.NotEmpty(json);
        Assert.Contains("\"source_site\"", json);
        Assert.Contains("\"discovered_files\"", json);
        Assert.Contains("\"processed_files\"", json);
    }

    [Fact]
    public void Roundtrip_PerSiteManifest_PreservesData()
    {
        var page = new PerSiteManifestPageEntry
        {
            SourceSite = "https://example.com",
            SourceHtml = "/article.html",
            SanitizedBaseName = "article",
            FinalFilename = "article",
            RelativeOutputPath = "article.md",
            SourceFingerprint = "abc123",
            OutputFingerprint = "def456",
            ExtractionConfidence = 0.95,
            Status = ProcessingStatus.Success
        };

        var originalManifest = new PerSiteManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceSite = "https://example.com",
            OutputDirectory = "/output",
            Pages = new List<PerSiteManifestPageEntry> { page },
            TotalDiscoveredFiles = 1,
            TotalSuccessfulFiles = 1,
            TotalSkippedFiles = 0,
            TotalFailedFiles = 0,
            Status = ProcessingStatus.Success,
            ConfigurationFingerprint = "fp-123",
            CreatedAt = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Utc)
        };

        var json = ManifestSerializer.SerializePerSiteManifest(originalManifest);
        var restoredManifest = ManifestSerializer.DeserializePerSiteManifest(json);

        Assert.Equal(originalManifest.TotalDiscoveredFiles, restoredManifest.TotalDiscoveredFiles);
        Assert.Equal(originalManifest.TotalSuccessfulFiles, restoredManifest.TotalSuccessfulFiles);
        Assert.Equal(originalManifest.Status, restoredManifest.Status);
        Assert.Single(restoredManifest.Pages);
        Assert.Equal(originalManifest.Pages[0].SourceSite, restoredManifest.Pages[0].SourceSite);
        Assert.Equal(originalManifest.Pages[0].FinalFilename, restoredManifest.Pages[0].FinalFilename);
    }
}

public class ManifestBuilderTests
{
    [Fact]
    public void CreatePerSiteManifest_WithSuccessfulPages()
    {
        var pages = new List<PerSiteManifestPageEntry>
        {
            new() { SourceSite = "site", SourceHtml = "/p1.html", SanitizedBaseName = "p1", FinalFilename = "p1", RelativeOutputPath = "p1.md", SourceFingerprint = "f1", OutputFingerprint = "o1", ExtractionConfidence = 0.9, Status = ProcessingStatus.Success },
            new() { SourceSite = "site", SourceHtml = "/p2.html", SanitizedBaseName = "p2", FinalFilename = "p2", RelativeOutputPath = "p2.md", SourceFingerprint = "f2", OutputFingerprint = "o2", ExtractionConfidence = 0.95, Status = ProcessingStatus.Success }
        };

        var manifest = ManifestBuilder.CreatePerSiteManifest(
            "https://example.com",
            "/source",
            "/output",
            "1.0",
            "1.0",
            pages
        );

        Assert.Equal(2, manifest.Pages.Count);
        Assert.Equal(2, manifest.TotalDiscoveredFiles);
        Assert.Equal(2, manifest.TotalSuccessfulFiles);
        Assert.Equal(ProcessingStatus.Success, manifest.Status);
    }

    [Fact]
    public void CreatePerSiteManifest_WithMixedStatuses()
    {
        var pages = new List<PerSiteManifestPageEntry>
        {
            new() { SourceSite = "site", SourceHtml = "/p1.html", SanitizedBaseName = "p1", FinalFilename = "p1", RelativeOutputPath = "p1.md", SourceFingerprint = "f1", OutputFingerprint = "o1", Status = ProcessingStatus.Success },
            new() { SourceSite = "site", SourceHtml = "/p2.html", SanitizedBaseName = "p2", FinalFilename = "p2", RelativeOutputPath = "p2.md", Status = ProcessingStatus.Skipped }
        };

        var manifest = ManifestBuilder.CreatePerSiteManifest(
            "https://example.com",
            "/source",
            "/output",
            "1.0",
            "1.0",
            pages
        );

        Assert.Equal(2, manifest.TotalDiscoveredFiles);
        Assert.Equal(1, manifest.TotalSuccessfulFiles);
        Assert.Equal(1, manifest.TotalSkippedFiles);
    }

    [Fact]
    public void CreateCollectionManifest_FromWebsiteEntries()
    {
        var websites = new List<CollectionManifestWebsiteEntry>
        {
            new() { SourceSite = "site1", OutputDirectory = "s1", DiscoveredFiles = 10, ProcessedFiles = 10, GeneratedMarkdownFiles = 10, Status = ProcessingStatus.Success },
            new() { SourceSite = "site2", OutputDirectory = "s2", DiscoveredFiles = 5, ProcessedFiles = 4, GeneratedMarkdownFiles = 4, Status = ProcessingStatus.Success }
        };

        var manifest = ManifestBuilder.CreateCollectionManifest(
            "/source",
            "/output",
            "1.0",
            "1.0",
            websites
        );

        Assert.Equal(2, manifest.Websites.Count);
        Assert.Equal(15, manifest.TotalDiscoveredFiles);
        Assert.Equal(14, manifest.TotalProcessedFiles);
        Assert.Equal(2, manifest.TotalWebsitesDiscovered);
        Assert.Equal(ProcessingStatus.Success, manifest.Status);
    }

    [Fact]
    public void CreateCollectionManifest_WithFailedWebsite()
    {
        var websites = new List<CollectionManifestWebsiteEntry>
        {
            new() { SourceSite = "site1", OutputDirectory = "s1", DiscoveredFiles = 10, ProcessedFiles = 10, GeneratedMarkdownFiles = 10, Status = ProcessingStatus.Success },
            new() { SourceSite = "site2", OutputDirectory = "s2", DiscoveredFiles = 5, ProcessedFiles = 0, GeneratedMarkdownFiles = 0, Status = ProcessingStatus.Failed }
        };

        var manifest = ManifestBuilder.CreateCollectionManifest(
            "/source",
            "/output",
            "1.0",
            "1.0",
            websites
        );

        Assert.Equal(ProcessingStatus.Failed, manifest.Status);
    }

    [Fact]
    public void ValidatePerSiteManifest_ValidManifest_ReturnsSuccess()
    {
        var page = new PerSiteManifestPageEntry { SourceSite = "site", SourceHtml = "p.html", SanitizedBaseName = "p", FinalFilename = "p", RelativeOutputPath = "p.md", SourceFingerprint = "f", OutputFingerprint = "o", Status = ProcessingStatus.Success };
        var manifest = new PerSiteManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceSite = "site",
            OutputDirectory = "/output",
            Pages = new List<PerSiteManifestPageEntry> { page },
            TotalDiscoveredFiles = 1,
            TotalSuccessfulFiles = 1,
            TotalSkippedFiles = 0,
            TotalFailedFiles = 0,
            Status = ProcessingStatus.Success
        };

        var result = ManifestBuilder.ValidatePerSiteManifest(manifest);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void ValidatePerSiteManifest_CountMismatch_ReturnsFalse()
    {
        var page = new PerSiteManifestPageEntry { SourceSite = "site", SourceHtml = "/p.html", SanitizedBaseName = "p", FinalFilename = "p", RelativeOutputPath = "p.md", SourceFingerprint = "f", OutputFingerprint = "o", Status = ProcessingStatus.Success };
        var manifest = new PerSiteManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceSite = "site",
            OutputDirectory = "/output",
            Pages = new List<PerSiteManifestPageEntry> { page },
            TotalDiscoveredFiles = 2,
            TotalSuccessfulFiles = 1,
            TotalSkippedFiles = 0,
            TotalFailedFiles = 0,
            Status = ProcessingStatus.Success
        };

        var result = ManifestBuilder.ValidatePerSiteManifest(manifest);

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void ValidateCollectionManifest_ValidManifest_ReturnsSuccess()
    {
        var website = new CollectionManifestWebsiteEntry { SourceSite = "site1", OutputDirectory = "s1", DiscoveredFiles = 10, ProcessedFiles = 10, GeneratedMarkdownFiles = 10, Status = ProcessingStatus.Success };
        var manifest = new CollectionManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceRoot = "/source",
            OutputRoot = "/output",
            Websites = new List<CollectionManifestWebsiteEntry> { website },
            TotalWebsitesDiscovered = 1,
            TotalWebsitesProcessed = 1,
            TotalDiscoveredFiles = 10,
            TotalProcessedFiles = 10,
            TotalGeneratedMarkdownFiles = 10,
            Status = ProcessingStatus.Success
        };

        var result = ManifestBuilder.ValidateCollectionManifest(manifest);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void ValidateCollectionManifest_CountMismatch_ReturnsFalse()
    {
        var website = new CollectionManifestWebsiteEntry { SourceSite = "site1", OutputDirectory = "s1", DiscoveredFiles = 10, ProcessedFiles = 10, GeneratedMarkdownFiles = 10, Status = ProcessingStatus.Success };
        var manifest = new CollectionManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceRoot = "/source",
            OutputRoot = "/output",
            Websites = new List<CollectionManifestWebsiteEntry> { website },
            TotalWebsitesDiscovered = 1,
            TotalWebsitesProcessed = 1,
            TotalDiscoveredFiles = 15,
            TotalProcessedFiles = 10,
            TotalGeneratedMarkdownFiles = 10,
            Status = ProcessingStatus.Success
        };

        var result = ManifestBuilder.ValidateCollectionManifest(manifest);

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void ValidatePerSiteManifest_RejectsMissingVersionAndSuccessfulFingerprints()
    {
        var manifest = new PerSiteManifest
        {
            ManifestVersion = "",
            ExtractorVersion = "",
            SourceSite = "site",
            OutputDirectory = "/output",
            Pages = new List<PerSiteManifestPageEntry>
            {
                new()
                {
                    SourceSite = "site",
                    SourceHtml = "page.html",
                    SanitizedBaseName = "page",
                    FinalFilename = "page",
                    RelativeOutputPath = "page.md",
                    Status = ProcessingStatus.Success
                }
            },
            TotalDiscoveredFiles = 1,
            TotalSuccessfulFiles = 1,
            Status = ProcessingStatus.Success
        };

        var result = ManifestBuilder.ValidatePerSiteManifest(manifest);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("ManifestVersion"));
        Assert.Contains(result.Errors, error => error.Contains("SourceFingerprint"));
        Assert.Contains(result.Errors, error => error.Contains("OutputFingerprint"));
    }

    [Fact]
    public void ValidateCollectionManifest_RejectsDuplicateOutputDirectories()
    {
        var manifest = new CollectionManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceRoot = "/source",
            OutputRoot = "/output",
            Websites = new List<CollectionManifestWebsiteEntry>
            {
                new() { SourceSite = "site1", OutputDirectory = "Shared", DiscoveredFiles = 1, ProcessedFiles = 1, GeneratedMarkdownFiles = 1, Status = ProcessingStatus.Success },
                new() { SourceSite = "site2", OutputDirectory = "shared", DiscoveredFiles = 1, ProcessedFiles = 1, GeneratedMarkdownFiles = 1, Status = ProcessingStatus.Success }
            },
            TotalWebsitesDiscovered = 2,
            TotalWebsitesProcessed = 2,
            TotalDiscoveredFiles = 2,
            TotalProcessedFiles = 2,
            TotalGeneratedMarkdownFiles = 2,
            Status = ProcessingStatus.Success
        };

        var result = ManifestBuilder.ValidateCollectionManifest(manifest);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Duplicate website output directory"));
    }

    [Fact]
    public void CollectionManifest_RoundTripsDiscoveryEvidenceAndReportReferences()
    {
        var evidence = new ManifestDiscoveryEvidence("hostname_directory", "example.com", "example.com");
        var website = new CollectionManifestWebsiteEntry
        {
            SourceSite = "example.com",
            OutputDirectory = "example.com",
            DiscoveryEvidence = new[] { evidence },
            ReportReferences = new[] { ".extractor/conversion-report.json" },
            Status = ProcessingStatus.Success
        };
        var manifest = new CollectionManifest
        {
            ManifestVersion = "1.0",
            ExtractorVersion = "1.0",
            SourceRoot = "/source",
            OutputRoot = "/output",
            ConfiguredWebsites = new[] { "example.com" },
            ReportReferences = new[] { ".extractor/collection-report.json" },
            Websites = new[] { website },
            TotalWebsitesDiscovered = 1,
            Status = ProcessingStatus.Success
        };

        var restored = ManifestSerializer.DeserializeCollectionManifest(
            ManifestSerializer.SerializeCollectionManifest(manifest));

        Assert.NotNull(restored);
        Assert.Equal("example.com", Assert.Single(restored.ConfiguredWebsites));
        Assert.Equal(".extractor/collection-report.json", Assert.Single(restored.ReportReferences));
        var restoredWebsite = Assert.Single(restored.Websites);
        Assert.Equal("hostname_directory", Assert.Single(restoredWebsite.DiscoveryEvidence).Type);
        Assert.Equal(".extractor/conversion-report.json", Assert.Single(restoredWebsite.ReportReferences));
    }

    [Fact]
    public void DeserializeManifest_CorruptJsonThrowsJsonException()
    {
        Assert.Throws<System.Text.Json.JsonException>(
            () => ManifestSerializer.DeserializeCollectionManifest("{ definitely-not-json"));
    }
}
