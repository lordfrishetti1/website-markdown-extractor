using WebsiteMarkdownExtractor.Reporting;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Reporting;

public sealed class QualityReportingTests
{
    [Fact]
    public void ConversionReportJsonAndMarkdownIncludeV11QualityFields()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "WME-QualityReport-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        // Use separate explicit roots so the report writer remains inside output.
        var source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
        var output = Directory.CreateDirectory(Path.Combine(root, "output")).FullName;
        var safety = new PathSafetyValidator(source, output);

        try
        {
            var writer = new ReportWriter(safety);
            var report = new ConversionReport
            {
                ReportVersion = "1",
                ProcessingMode = "extract",
                SourceSite = "example.org",
                OutputDirectory = "example.org",
                Pages = new[]
                {
                    new PageReportEntry
                    {
                        SourceSite = "example.org",
                        RelativeSourcePath = "article.html",
                        Status = "converted",
                        DetectedTitle = "Historic article",
                        TitleEvidence = new[] { "ArticleHeader: prominent title followed by metadata." },
                        Author = "Mary Writer",
                        PublicationDate = "2024-01-02",
                        OriginalDateText = "Tuesday, January 2, 2024 at 10:00AM",
                        Category = "Church Life",
                        MetadataEvidence = new[] { "category/article-header-category/Medium: Adjacent category." },
                        DetectedLanguage = "English",
                        MissingImages = new[] { "missing.jpg" },
                        ExactDuplicateGroupId = "exact-0001",
                        OutputQualityValid = true,
                        OutputQualityRequiresReview = true,
                        OutputQualityDiagnostics = new[]
                        {
                            "review:content-nearly-empty"
                        },
                        Warnings = new[] { "Missing local image: missing.jpg" }
                    }
                },
                Totals = new Dictionary<string, int>
                {
                    ["pages"] = 1,
                    ["converted"] = 1
                }
            };

            var result = writer.WriteConversionReport(
                Path.Combine(output, "example.org"),
                report);

            Assert.True(File.Exists(result.Paths["json"]));
            Assert.True(File.Exists(result.Paths["csv"]));
            Assert.True(File.Exists(result.Paths["md"]));

            var json = File.ReadAllText(result.Paths["json"]);
            var csv = File.ReadAllText(result.Paths["csv"]);
            var markdown = File.ReadAllText(result.Paths["md"]);
            Assert.Contains("\"author\": \"Mary Writer\"", json);
            Assert.Contains("\"category\": \"Church Life\"", json);
            Assert.Contains("\"original_date_text\": \"Tuesday, January 2, 2024 at 10:00AM\"", json);
            Assert.Contains("\"detected_language\": \"English\"", json);
            Assert.Contains("\"missing_images\"", json);
            Assert.Contains("\"output_quality_valid\": true", json);
            Assert.Contains("exact_duplicate_group_id", csv);
            Assert.Contains("output_quality_diagnostics", csv);
            Assert.Contains("metadata_evidence", csv);
            Assert.Contains("Church Life", csv);
            Assert.Contains("Tuesday, January 2, 2024 at 10:00AM", csv);
            Assert.Contains("Mary Writer", markdown);
            Assert.Contains("Adjacent category.", markdown);
            Assert.Contains("exact-0001", markdown);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void CollectionReportSurvivesPageFailureAndIncludesFailureDetails()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "WME-CollectionReport-" + Guid.NewGuid().ToString("N"));
        var source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
        var output = Directory.CreateDirectory(Path.Combine(root, "output")).FullName;
        var safety = new PathSafetyValidator(source, output);

        try
        {
            var writer = new ReportWriter(safety);
            var report = new CollectionReport
            {
                ReportVersion = "1",
                ProcessingMode = "extract",
                Websites = new[] { "example.org" },
                Pages = new[]
                {
                    new PageReportEntry
                    {
                        SourceSite = "example.org",
                        RelativeSourcePath = "broken.html",
                        Status = "failed-output-validation",
                        OutputQualityValid = false,
                        OutputQualityDiagnostics = new[]
                        {
                            "error:frontmatter/duplicate-key: Frontmatter contains duplicate key 'title'."
                        },
                        FailureDetails = "Generated output failed quality validation.",
                        Warnings = new[] { "Existing Markdown was preserved." }
                    }
                },
                Totals = new Dictionary<string, int>
                {
                    ["pages"] = 1,
                    ["failed"] = 1
                },
                Warnings = new[] { "One page failed output validation." }
            };

            var result = writer.WriteCollectionReport(output, report);
            var json = File.ReadAllText(result.Paths["json"]);
            var csv = File.ReadAllText(result.Paths["csv"]);
            var markdown = File.ReadAllText(result.Paths["md"]);

            Assert.Contains("failed-output-validation", json);
            Assert.Contains("duplicate-key", json);
            Assert.Contains("output_quality_diagnostics", csv);
            Assert.Contains("broken.html", markdown);
            Assert.Contains("Existing Markdown was preserved.", markdown);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
