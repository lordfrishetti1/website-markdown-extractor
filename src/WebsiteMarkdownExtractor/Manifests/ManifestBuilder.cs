using System;
using System.Collections.Generic;
using System.Linq;

namespace WebsiteMarkdownExtractor.Manifests;

/// <summary>
/// Builds and validates manifests from processing results.
/// </summary>
public static class ManifestBuilder
{
    /// <summary>
    /// Creates a per-website manifest from processing results.
    /// </summary>
    public static PerSiteManifest CreatePerSiteManifest(
        string sourceSite,
        string sourceRoot,
        string outputDirectory,
        string manifestVersion,
        string extractorVersion,
        IEnumerable<PerSiteManifestPageEntry> pages,
        string? configurationFingerprint = null,
        ProcessingStatus? overallStatus = null,
        IEnumerable<string>? warnings = null)
    {
        if (string.IsNullOrEmpty(sourceSite)) throw new ArgumentException("SourceSite is required", nameof(sourceSite));
        if (string.IsNullOrEmpty(outputDirectory)) throw new ArgumentException("OutputDirectory is required", nameof(outputDirectory));
        if (string.IsNullOrEmpty(manifestVersion)) throw new ArgumentException("ManifestVersion is required", nameof(manifestVersion));
        if (string.IsNullOrEmpty(extractorVersion)) throw new ArgumentException("ExtractorVersion is required", nameof(extractorVersion));
        if (pages == null) throw new ArgumentNullException(nameof(pages));

        var pageList = pages.ToList();

        var perSiteManifest = new PerSiteManifest
        {
            ManifestVersion = manifestVersion,
            ExtractorVersion = extractorVersion,
            ConfigurationFingerprint = configurationFingerprint,
            SourceSite = sourceSite,
            SourceRoot = sourceRoot,
            OutputDirectory = outputDirectory,
            Pages = pageList.AsReadOnly(),
            TotalDiscoveredFiles = pageList.Count,
            TotalSuccessfulFiles = pageList.Count(p => p.Status == ProcessingStatus.Success),
            TotalSkippedFiles = pageList.Count(p => p.Status == ProcessingStatus.Skipped),
            TotalFailedFiles = pageList.Count(p => p.Status == ProcessingStatus.Failed),
            Warnings = (warnings ?? Enumerable.Empty<string>()).ToList().AsReadOnly(),
            Status = overallStatus ?? DetermineStatus(pageList),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        return perSiteManifest;
    }

    /// <summary>
    /// Creates a collection manifest from website results.
    /// </summary>
    public static CollectionManifest CreateCollectionManifest(
        string sourceRoot,
        string outputRoot,
        string manifestVersion,
        string extractorVersion,
        IEnumerable<CollectionManifestWebsiteEntry> websites,
        ProcessingStatus? overallStatus = null,
        IEnumerable<string>? warnings = null)
    {
        if (string.IsNullOrEmpty(sourceRoot)) throw new ArgumentException("SourceRoot is required", nameof(sourceRoot));
        if (string.IsNullOrEmpty(outputRoot)) throw new ArgumentException("OutputRoot is required", nameof(outputRoot));
        if (string.IsNullOrEmpty(manifestVersion)) throw new ArgumentException("ManifestVersion is required", nameof(manifestVersion));
        if (string.IsNullOrEmpty(extractorVersion)) throw new ArgumentException("ExtractorVersion is required", nameof(extractorVersion));
        if (websites == null) throw new ArgumentNullException(nameof(websites));

        var websiteList = websites.ToList();

        var collectionManifest = new CollectionManifest
        {
            ManifestVersion = manifestVersion,
            ExtractorVersion = extractorVersion,
            SourceRoot = sourceRoot,
            OutputRoot = outputRoot,
            Websites = websiteList.AsReadOnly(),
            TotalWebsitesDiscovered = websiteList.Count,
            TotalWebsitesProcessed = websiteList.Count(w => w.Status != ProcessingStatus.Failed),
            TotalDiscoveredFiles = websiteList.Sum(w => w.DiscoveredFiles),
            TotalProcessedFiles = websiteList.Sum(w => w.ProcessedFiles),
            TotalGeneratedMarkdownFiles = websiteList.Sum(w => w.GeneratedMarkdownFiles),
            Warnings = (warnings ?? Enumerable.Empty<string>()).ToList().AsReadOnly(),
            Status = overallStatus ?? DetermineStatus(websiteList),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        return collectionManifest;
    }

    /// <summary>
    /// Determines overall processing status from individual page statuses.
    /// </summary>
    private static ProcessingStatus DetermineStatus(IReadOnlyList<PerSiteManifestPageEntry> pages)
    {
        if (pages.Count == 0)
            return ProcessingStatus.Pending;

        if (pages.Any(p => p.Status == ProcessingStatus.Failed))
            return ProcessingStatus.Failed;

        if (pages.Any(p => p.Status == ProcessingStatus.RequiresReview))
            return ProcessingStatus.RequiresReview;

        if (pages.Any(p => p.Status == ProcessingStatus.Success))
            return ProcessingStatus.Success;

        if (pages.Any(p => p.Status == ProcessingStatus.Skipped))
            return ProcessingStatus.Skipped;

        return ProcessingStatus.Pending;
    }

    /// <summary>
    /// Determines overall processing status from individual website statuses.
    /// </summary>
    private static ProcessingStatus DetermineStatus(IReadOnlyList<CollectionManifestWebsiteEntry> websites)
    {
        if (websites.Count == 0)
            return ProcessingStatus.Pending;

        if (websites.Any(w => w.Status == ProcessingStatus.Failed))
            return ProcessingStatus.Failed;

        if (websites.Any(w => w.Status == ProcessingStatus.RequiresReview))
            return ProcessingStatus.RequiresReview;

        if (websites.Any(w => w.Status == ProcessingStatus.Success))
            return ProcessingStatus.Success;

        if (websites.Any(w => w.Status == ProcessingStatus.Skipped))
            return ProcessingStatus.Skipped;

        return ProcessingStatus.Pending;
    }

    /// <summary>
    /// Validates that a per-website manifest is correct.
    /// </summary>
    public static ManifestValidationResult ValidatePerSiteManifest(PerSiteManifest manifest)
    {
        if (manifest == null)
            return new ManifestValidationResult(false, new[] { "Manifest is null" });

        var errors = new List<string>();

        if (string.IsNullOrEmpty(manifest.ManifestVersion))
            errors.Add("ManifestVersion is required");
        if (string.IsNullOrEmpty(manifest.ExtractorVersion))
            errors.Add("ExtractorVersion is required");

        if (string.IsNullOrEmpty(manifest.SourceSite))
            errors.Add("SourceSite is required");

        if (string.IsNullOrEmpty(manifest.OutputDirectory))
            errors.Add("OutputDirectory is required");

        if (manifest.Pages == null)
            errors.Add("Pages collection is null");
        else
        {
            // Verify count totals match actual counts
            var totalPages = manifest.Pages.Count;
            var actualSuccess = manifest.Pages.Count(p => p.Status == ProcessingStatus.Success);
            var actualSkipped = manifest.Pages.Count(p => p.Status == ProcessingStatus.Skipped);
            var actualFailed = manifest.Pages.Count(p => p.Status == ProcessingStatus.Failed);

            if (manifest.TotalDiscoveredFiles != totalPages)
                errors.Add($"TotalDiscoveredFiles mismatch: reported {manifest.TotalDiscoveredFiles}, actual {totalPages}");

            if (manifest.TotalSuccessfulFiles != actualSuccess)
                errors.Add($"TotalSuccessfulFiles mismatch: reported {manifest.TotalSuccessfulFiles}, actual {actualSuccess}");

            if (manifest.TotalSkippedFiles != actualSkipped)
                errors.Add($"TotalSkippedFiles mismatch: reported {manifest.TotalSkippedFiles}, actual {actualSkipped}");

            if (manifest.TotalFailedFiles != actualFailed)
                errors.Add($"TotalFailedFiles mismatch: reported {manifest.TotalFailedFiles}, actual {actualFailed}");

            // Verify all pages have required fields
            foreach (var (page, index) in manifest.Pages.Select((p, i) => (p, i)))
            {
                if (string.IsNullOrEmpty(page.SourceHtml))
                    errors.Add($"Page {index}: SourceHtml is required");
                else if (page.SourceHtml.Contains('\\') || page.SourceHtml.StartsWith('/') || page.SourceHtml.StartsWith("http:", StringComparison.OrdinalIgnoreCase) || page.SourceHtml.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
                    errors.Add($"Page {index}: SourceHtml must be a normalized forward-slash relative path");

                if (string.IsNullOrEmpty(page.FinalFilename))
                    errors.Add($"Page {index}: FinalFilename is required");

                if (string.IsNullOrEmpty(page.RelativeOutputPath))
                    errors.Add($"Page {index}: RelativeOutputPath is required");
                else if (page.RelativeOutputPath.Contains('\\') || page.RelativeOutputPath.StartsWith('/'))
                    errors.Add($"Page {index}: RelativeOutputPath must be a normalized forward-slash relative path");

                if (page.Status == ProcessingStatus.Success)
                {
                    if (string.IsNullOrEmpty(page.SourceFingerprint))
                        errors.Add($"Page {index}: SourceFingerprint is required when status is success");
                    if (string.IsNullOrEmpty(page.OutputFingerprint))
                        errors.Add($"Page {index}: OutputFingerprint is required when status is success");
                }
            }
        }

        return new ManifestValidationResult(errors.Count == 0, errors);
    }

    /// <summary>
    /// Validates that a collection manifest is correct.
    /// </summary>
    public static ManifestValidationResult ValidateCollectionManifest(CollectionManifest manifest)
    {
        if (manifest == null)
            return new ManifestValidationResult(false, new[] { "Manifest is null" });

        var errors = new List<string>();

        if (string.IsNullOrEmpty(manifest.ManifestVersion))
            errors.Add("ManifestVersion is required");
        if (string.IsNullOrEmpty(manifest.ExtractorVersion))
            errors.Add("ExtractorVersion is required");

        if (string.IsNullOrEmpty(manifest.SourceRoot))
            errors.Add("SourceRoot is required");

        if (string.IsNullOrEmpty(manifest.OutputRoot))
            errors.Add("OutputRoot is required");

        if (manifest.Websites == null)
            errors.Add("Websites collection is null");
        else
        {
            // Verify count totals match actual counts
            var totalWebsites = manifest.Websites.Count;
            var actualProcessed = manifest.Websites.Count(w => w.Status != ProcessingStatus.Failed);
            var actualDiscoveredFiles = manifest.Websites.Sum(w => w.DiscoveredFiles);
            var actualProcessedFiles = manifest.Websites.Sum(w => w.ProcessedFiles);
            var actualGeneratedMarkdown = manifest.Websites.Sum(w => w.GeneratedMarkdownFiles);

            if (manifest.TotalWebsitesDiscovered != totalWebsites)
                errors.Add($"TotalWebsitesDiscovered mismatch: reported {manifest.TotalWebsitesDiscovered}, actual {totalWebsites}");

            if (manifest.TotalWebsitesProcessed != actualProcessed)
                errors.Add($"TotalWebsitesProcessed mismatch: reported {manifest.TotalWebsitesProcessed}, actual {actualProcessed}");

            if (manifest.TotalDiscoveredFiles != actualDiscoveredFiles)
                errors.Add($"TotalDiscoveredFiles mismatch: reported {manifest.TotalDiscoveredFiles}, actual {actualDiscoveredFiles}");

            if (manifest.TotalProcessedFiles != actualProcessedFiles)
                errors.Add($"TotalProcessedFiles mismatch: reported {manifest.TotalProcessedFiles}, actual {actualProcessedFiles}");

            if (manifest.TotalGeneratedMarkdownFiles != actualGeneratedMarkdown)
                errors.Add($"TotalGeneratedMarkdownFiles mismatch: reported {manifest.TotalGeneratedMarkdownFiles}, actual {actualGeneratedMarkdown}");

            // Verify all websites have required fields
            foreach (var (website, index) in manifest.Websites.Select((w, i) => (w, i)))
            {
                if (string.IsNullOrEmpty(website.SourceSite))
                    errors.Add($"Website {index}: SourceSite is required");

                if (string.IsNullOrEmpty(website.OutputDirectory))
                    errors.Add($"Website {index}: OutputDirectory is required");
            }

            var duplicateOutputDirectories = manifest.Websites
                .Where(website => !string.IsNullOrEmpty(website.OutputDirectory))
                .GroupBy(website => website.OutputDirectory, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key);

            foreach (var outputDirectory in duplicateOutputDirectories)
                errors.Add($"Duplicate website output directory: {outputDirectory}");
        }

        return new ManifestValidationResult(errors.Count == 0, errors);
    }
}

/// <summary>
/// Result of manifest validation.
/// </summary>
public sealed class ManifestValidationResult
{
    public bool IsValid { get; }
    public IReadOnlyList<string> Errors { get; }

    public ManifestValidationResult(bool isValid, IEnumerable<string> errors)
    {
        IsValid = isValid;
        Errors = (errors ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
    }
}
