using System.Text;
using System.Text.Json;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Reporting;

public sealed record ReportWriteResult(
    IReadOnlyList<string> WrittenPaths,
    IReadOnlyDictionary<string, string> Paths);

public sealed class ReportWriter
{
    private readonly AtomicOutputWriter _atomicWriter;
    private readonly PathSafetyValidator _pathSafety;

    public ReportWriter(PathSafetyValidator pathSafety)
    {
        _pathSafety = pathSafety ?? throw new ArgumentNullException(nameof(pathSafety));
        _atomicWriter = new AtomicOutputWriter(pathSafety);
    }

    public ReportWriteResult WriteCollectionReport(string outputRoot, CollectionReport report)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);
        ArgumentNullException.ThrowIfNull(report);

        var metadataDirectory = Path.Combine(outputRoot, ".extractor");
        return WriteReportSet(
            metadataDirectory,
            "collection-report",
            SerializeJson(report),
            SerializeCsv(report.Pages),
            SerializeCollectionMarkdown(report),
            report.Pages.Count);
    }

    public ReportWriteResult WriteConversionReport(
        string websiteOutputDirectory,
        ConversionReport report)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(websiteOutputDirectory);
        ArgumentNullException.ThrowIfNull(report);

        var metadataDirectory = Path.Combine(websiteOutputDirectory, ".extractor");
        return WriteReportSet(
            metadataDirectory,
            "conversion-report",
            SerializeJson(report),
            SerializeCsv(report.Pages),
            SerializeConversionMarkdown(report),
            report.Pages.Count);
    }

    private ReportWriteResult WriteReportSet(
        string metadataDirectory,
        string baseName,
        string json,
        string csv,
        string markdown,
        int pageCount)
    {
        var formats = new[]
        {
            ("json", json),
            ("csv", csv),
            ("md", markdown)
        };

        var written = new List<string>();
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (extension, content) in formats)
        {
            var destination = Path.Combine(metadataDirectory, $"{baseName}.{extension}");
            var write = _atomicWriter.WriteUtf8Text(destination, content);
            written.Add(write.DestinationPath);
            paths[extension] = write.DestinationPath;
        }

        return new ReportWriteResult(written.AsReadOnly(), paths);
    }

    private static string SerializeJson<T>(T report) =>
        JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        });

    private static string SerializeCsv(IReadOnlyList<PageReportEntry> pages)
    {
        var headers = new[]
        {
            "source_site","relative_source_path","status","detected_title","title_source",
            "template_id","matched_rule_profile","content_selector_or_method",
            "meaningful_character_count","meaningful_word_count","link_density","confidence",
            "preferred_filename","final_filename","collision_status","error_page_status",
            "sanitization_decisions","table_conversions","boilerplate_decisions",
            "author","publication_date","modification_date","original_date_text","category","title_evidence","metadata_evidence","detected_language",
            "metadata_confidence","language_confidence","missing_images","asset_references",
            "exact_duplicate_group_id","near_duplicate_group_ids",
            "output_quality_valid","output_quality_requires_review","output_quality_diagnostics",
            "confidence_model_version","selection_source","selection_confidence","selection_status",
            "boilerplate_confidence_status","completeness_confidence_status","structure_confidence_status",
            "metadata_confidence_status","language_confidence_status","validity_confidence_status","disposition",
            "completeness_retention","completeness_evidence",
            "disposition_reason","processing_state",
            "source_fingerprint_status","output_modification_status","warnings","failure_details"
        };

        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", headers));
        foreach (var page in pages)
        {
            var values = new[]
            {
                page.SourceSite,page.RelativeSourcePath,page.Status,page.DetectedTitle,page.TitleSource,
                page.TemplateId,page.MatchedRuleProfile,page.ContentSelectorOrMethod,
                page.MeaningfulCharacterCount.ToString(),page.MeaningfulWordCount.ToString(),
                page.LinkDensity?.ToString("0.####") ?? "",page.Confidence?.ToString("0.####") ?? "",
                page.PreferredFilename,page.FinalFilename,page.CollisionStatus,page.ErrorPageStatus,
                string.Join(" | ", page.SanitizationDecisions),
                string.Join(" | ", page.TableConversions),
                string.Join(" | ", page.BoilerplateDecisions),
                page.Author,page.PublicationDate,page.ModificationDate,page.OriginalDateText,page.Category,
                string.Join(" | ", page.TitleEvidence),
                string.Join(" | ", page.MetadataEvidence),
                page.DetectedLanguage,
                page.MetadataConfidence?.ToString("0.####") ?? "",
                page.LanguageConfidence?.ToString("0.####") ?? "",
                string.Join(" | ", page.MissingImages),
                string.Join(" | ", page.AssetReferences),
                page.ExactDuplicateGroupId,
                string.Join(" | ", page.NearDuplicateGroupIds),
                page.OutputQualityValid ? "true" : "false",
                page.OutputQualityRequiresReview ? "true" : "false",
                string.Join(" | ", page.OutputQualityDiagnostics),
                page.ConfidenceModel.ModelVersion,
                page.ConfidenceModel.SelectionSource,
                page.ConfidenceModel.Selection.Confidence?.ToString("0.####") ?? "",
                page.ConfidenceModel.Selection.Status,
                page.ConfidenceModel.Boilerplate.Status,
                page.ConfidenceModel.Completeness.Status,
                page.ConfidenceModel.Structure.Status,
                page.ConfidenceModel.Metadata.Status,
                page.ConfidenceModel.Language.Status,
                page.ConfidenceModel.Validity.Status,
                page.ConfidenceModel.Disposition,
                page.ConfidenceModel.Completeness.Confidence?.ToString("0.####") ?? "",
                string.Join(" | ", page.ConfidenceModel.Completeness.Evidence),
                page.DispositionReason ?? page.ConfidenceModel.DispositionReason,
                page.ProcessingState ?? page.ConfidenceModel.ProcessingState,
                page.SourceFingerprintStatus,page.OutputModificationStatus,
                string.Join(" | ", page.Warnings),page.FailureDetails
            };
            sb.AppendLine(string.Join(",", values.Select(EscapeCsv)));
        }

        return sb.ToString();
    }

    private static string EscapeCsv(string? value)
    {
        if (value is null)
            return "";
        var escaped = value.Replace("\"", "\"\"");
        return escaped.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0
            ? $"\"{escaped}\""
            : escaped;
    }

    private static string SerializeConversionMarkdown(ConversionReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Conversion Report");
        sb.AppendLine();
        sb.AppendLine($"- Report version: {report.ReportVersion}");
        sb.AppendLine($"- Processing mode: {report.ProcessingMode}");
        sb.AppendLine($"- Source site: {report.SourceSite}");
        sb.AppendLine();
        AppendTotals(sb, report.Totals);
        sb.AppendLine();
        sb.AppendLine("## Pages");
        sb.AppendLine();
        sb.AppendLine("| Status | Source | Title | Title evidence | Final filename | Legacy confidence | Selection source | Disposition | Disposition reason | Processing state | Structure | Language | Author | Date | Original date text | Category | Metadata evidence | Quality | Duplicate | Warnings |");
        sb.AppendLine("|---|---|---|---|---|---:|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var page in report.Pages)
        {
            sb.Append("| ")
              .Append(EscapeMarkdown(page.Status)).Append(" | ")
              .Append(EscapeMarkdown(page.RelativeSourcePath)).Append(" | ")
              .Append(EscapeMarkdown(page.DetectedTitle)).Append(" | ")
              .Append(EscapeMarkdown(string.Join("; ", page.TitleEvidence))).Append(" | ")
              .Append(EscapeMarkdown(page.FinalFilename)).Append(" | ")
              .Append(page.Confidence?.ToString("0.####") ?? "").Append(" | ")
              .Append(EscapeMarkdown(page.ConfidenceModel.SelectionSource)).Append(" | ")
              .Append(EscapeMarkdown(page.ConfidenceModel.Disposition)).Append(" | ")
              .Append(EscapeMarkdown(page.DispositionReason ?? page.ConfidenceModel.DispositionReason)).Append(" | ")
              .Append(EscapeMarkdown(page.ProcessingState ?? page.ConfidenceModel.ProcessingState)).Append(" | ")
              .Append(EscapeMarkdown(page.ConfidenceModel.Structure.Status)).Append(" | ")
              .Append(EscapeMarkdown(page.DetectedLanguage)).Append(" | ")
              .Append(EscapeMarkdown(page.Author)).Append(" | ")
              .Append(EscapeMarkdown(page.PublicationDate)).Append(" | ")
              .Append(EscapeMarkdown(page.OriginalDateText)).Append(" | ")
              .Append(EscapeMarkdown(page.Category)).Append(" | ")
              .Append(EscapeMarkdown(string.Join("; ", page.MetadataEvidence))).Append(" | ")
              .Append(page.OutputQualityValid ? "valid" : "invalid")
              .Append(page.OutputQualityRequiresReview ? "/review" : "").Append(" | ")
              .Append(EscapeMarkdown(page.ExactDuplicateGroupId ??
                                        (page.NearDuplicateGroupIds.Count > 0
                                            ? string.Join(", ", page.NearDuplicateGroupIds)
                                            : null))).Append(" | ")
              .Append(EscapeMarkdown(string.Join("; ", page.Warnings))).AppendLine(" |");
        }
        return sb.ToString();
    }

    private static string SerializeCollectionMarkdown(CollectionReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Collection Report");
        sb.AppendLine();
        sb.AppendLine($"- Report version: {report.ReportVersion}");
        sb.AppendLine($"- Processing mode: {report.ProcessingMode}");
        sb.AppendLine();
        AppendTotals(sb, report.Totals);
        sb.AppendLine();
        sb.AppendLine("## Websites");
        sb.AppendLine();
        foreach (var website in report.Websites)
            sb.AppendLine($"- {EscapeMarkdown(website)}");
        sb.AppendLine();
        sb.AppendLine("## Pages");
        sb.AppendLine();
        sb.AppendLine("| Status | Source site | Source | Title | Title evidence | Language | Author | Original date text | Category | Metadata evidence | Quality | Duplicate | Failure details | Warnings |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var page in report.Pages)
        {
            sb.Append("| ")
              .Append(EscapeMarkdown(page.Status)).Append(" | ")
              .Append(EscapeMarkdown(page.SourceSite)).Append(" | ")
              .Append(EscapeMarkdown(page.RelativeSourcePath)).Append(" | ")
              .Append(EscapeMarkdown(page.DetectedTitle)).Append(" | ")
              .Append(EscapeMarkdown(string.Join("; ", page.TitleEvidence))).Append(" | ")
              .Append(EscapeMarkdown(page.DetectedLanguage)).Append(" | ")
              .Append(EscapeMarkdown(page.Author)).Append(" | ")
              .Append(EscapeMarkdown(page.OriginalDateText)).Append(" | ")
              .Append(EscapeMarkdown(page.Category)).Append(" | ")
              .Append(EscapeMarkdown(string.Join("; ", page.MetadataEvidence))).Append(" | ")
              .Append(page.OutputQualityValid ? "valid" : "invalid")
              .Append(page.OutputQualityRequiresReview ? "/review" : "").Append(" | ")
              .Append(EscapeMarkdown(page.ExactDuplicateGroupId ??
                                        (page.NearDuplicateGroupIds.Count > 0
                                            ? string.Join(", ", page.NearDuplicateGroupIds)
                                            : null))).Append(" | ")
              .Append(EscapeMarkdown(page.FailureDetails)).Append(" | ")
              .Append(EscapeMarkdown(string.Join("; ", page.Warnings))).AppendLine(" |");
        }
        return sb.ToString();
    }

    private static void AppendTotals(StringBuilder sb, IReadOnlyDictionary<string, int> totals)
    {
        sb.AppendLine("## Totals");
        sb.AppendLine();
        foreach (var total in totals.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            sb.AppendLine($"- {total.Key}: {total.Value}");
    }

    private static string EscapeMarkdown(string? value) =>
        (value ?? "").Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");

}
