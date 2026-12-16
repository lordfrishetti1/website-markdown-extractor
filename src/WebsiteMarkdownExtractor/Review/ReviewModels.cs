using System.Text.Json.Serialization;

namespace WebsiteMarkdownExtractor.Review;

public sealed class ReviewManifest
{
    [JsonPropertyName("manifest_version")]
    public string ManifestVersion { get; set; } = "";

    [JsonPropertyName("sampling_seed")]
    public string SamplingSeed { get; set; } = "";

    [JsonPropertyName("target_rows")]
    public int TargetRows { get; set; }

    [JsonPropertyName("tuning_rows")]
    public int TuningRows { get; set; }

    [JsonPropertyName("held_out_rows")]
    public int HeldOutRows { get; set; }

    [JsonPropertyName("rows")]
    public List<ReviewManifestRow> Rows { get; set; } = new();
}

public sealed class ReviewManifestRow
{
    [JsonPropertyName("source_path")]
    public string SourcePath { get; set; } = "";

    [JsonPropertyName("source_hash")]
    public string SourceHash { get; set; } = "";

    [JsonPropertyName("website")]
    public string Website { get; set; } = "";

    [JsonPropertyName("stratum")]
    public string Stratum { get; set; } = "";

    [JsonPropertyName("split")]
    public string Split { get; set; } = "tuning";

    [JsonPropertyName("existing_confidence")]
    public double? ExistingConfidence { get; set; }

    [JsonPropertyName("existing_disposition")]
    public string ExistingDisposition { get; set; } = "unclassified";
}

public sealed class ReviewRecord
{
    [JsonPropertyName("schema_version")]
    public string SchemaVersion { get; set; } = "human-review-v1";

    [JsonPropertyName("stable_sample_id")]
    public string StableSampleId { get; set; } = "";

    [JsonPropertyName("source_path")]
    public string SourcePath { get; set; } = "";

    [JsonPropertyName("source_fingerprint")]
    public string SourceFingerprint { get; set; } = "";

    [JsonPropertyName("extractor_version")]
    public string ExtractorVersion { get; set; } = "";

    [JsonPropertyName("configuration_fingerprint")]
    public string ConfigurationFingerprint { get; set; } = "";

    [JsonPropertyName("extraction_confidence")]
    public double? ExtractionConfidence { get; set; }

    [JsonPropertyName("extraction_disposition")]
    public string ExtractionDisposition { get; set; } = "";

    [JsonPropertyName("content_selection")]
    public string? ContentSelection { get; set; }

    [JsonPropertyName("content_completeness")]
    public string? ContentCompleteness { get; set; }

    [JsonPropertyName("boilerplate_removal")]
    public string? BoilerplateRemoval { get; set; }

    [JsonPropertyName("structural_fidelity")]
    public string? StructuralFidelity { get; set; }

    [JsonPropertyName("table_image_fidelity")]
    public string? TableImageFidelity { get; set; }

    [JsonPropertyName("metadata_accuracy")]
    public string? MetadataAccuracy { get; set; }

    [JsonPropertyName("page_classification")]
    public string? PageClassification { get; set; }

    [JsonPropertyName("extractor_classification_correct")]
    public bool? ExtractorClassificationCorrect { get; set; }

    [JsonPropertyName("overall_verdict")]
    public string? OverallVerdict { get; set; }

    [JsonPropertyName("review_notes")]
    public string ReviewNotes { get; set; } = "";

    [JsonPropertyName("review_timestamp")]
    public DateTimeOffset? ReviewTimestamp { get; set; }

    [JsonPropertyName("skipped")]
    public bool Skipped { get; set; }
}
