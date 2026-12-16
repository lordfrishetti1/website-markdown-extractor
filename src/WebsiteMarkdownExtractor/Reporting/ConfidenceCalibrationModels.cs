namespace WebsiteMarkdownExtractor.Reporting;

public enum ConfidenceHumanLabel
{
    Correct,
    MostlyComplete,
    MissingContent,
    WrongContainer,
    ContaminatedBoilerplate,
    StructuralLoss,
    Rejected
}

public sealed record ConfidenceCalibrationRow(
    string SourcePath,
    string SourceHash,
    string Website,
    string Stratum,
    string Split,
    ConfidenceHumanLabel? HumanLabel,
    double? ExistingConfidence,
    string ExistingDisposition);

public sealed record ConfidenceCalibrationMetrics(
    int TuningRows,
    int HeldOutRows,
    int LabeledRows,
    int UnlabeledRows,
    int FalsePositives,
    int FalseNegatives,
    double LabeledReadyRate,
    IReadOnlyDictionary<string, int> LabelCounts,
    IReadOnlyDictionary<string, int> DispositionCounts);

public sealed record ConfidenceCalibrationManifest(
    string ManifestVersion,
    string SamplingSeed,
    int TargetRows,
    int TuningRows,
    int HeldOutRows,
    IReadOnlyList<ConfidenceCalibrationRow> Rows);
