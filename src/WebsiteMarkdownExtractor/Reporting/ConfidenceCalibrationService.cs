using System.Security.Cryptography;
using System.Text;

namespace WebsiteMarkdownExtractor.Reporting;

public sealed class ConfidenceCalibrationService
{
    public const string ManifestVersion = "confidence-calibration-v1";
    public const string Seed = "20261215";

    public string SplitFor(string stratum, string sourcePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stratum);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        var input = Encoding.UTF8.GetBytes(
            $"{Seed}|{stratum}|{sourcePath}");
        var hash = SHA256.HashData(input);
        var value = BitConverter.ToUInt32(hash, 0);
        return value % 5 < 2 ? "held-out" : "tuning";
    }

    public ConfidenceCalibrationMetrics Calculate(
        IReadOnlyList<ConfidenceCalibrationRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var tuning = rows.Count(row =>
            string.Equals(row.Split, "tuning", StringComparison.OrdinalIgnoreCase));
        var heldOut = rows.Count(row =>
            string.Equals(row.Split, "held-out", StringComparison.OrdinalIgnoreCase));
        var labeled = rows.Where(row => row.HumanLabel is not null).ToArray();
        var unlabeled = rows.Count - labeled.Length;

        var labelCounts = labeled
            .GroupBy(row => row.HumanLabel!.Value)
            .ToDictionary(
                group => group.Key.ToString(),
                group => group.Count(),
                StringComparer.OrdinalIgnoreCase);
        var dispositionCounts = rows
            .GroupBy(row => row.ExistingDisposition,
                StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.Count(),
                StringComparer.OrdinalIgnoreCase);

        var falsePositives = labeled.Count(row =>
            IsReady(row.ExistingDisposition) &&
            !IsCorrect(row.HumanLabel));
        var falseNegatives = labeled.Count(row =>
            !IsReady(row.ExistingDisposition) &&
            IsCorrect(row.HumanLabel));
        var labeledReadyRate = labeled.Length == 0
            ? 0
            : labeled.Count(row => IsReady(row.ExistingDisposition)) /
              (double)labeled.Length;

        return new ConfidenceCalibrationMetrics(
            tuning,
            heldOut,
            labeled.Length,
            unlabeled,
            falsePositives,
            falseNegatives,
            labeledReadyRate,
            labelCounts,
            dispositionCounts);
    }

    public ConfidenceCalibrationManifest BuildManifest(
        IReadOnlyList<ConfidenceCalibrationRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var metrics = Calculate(rows);
        return new ConfidenceCalibrationManifest(
            ManifestVersion,
            Seed,
            rows.Count,
            metrics.TuningRows,
            metrics.HeldOutRows,
            rows
                .OrderBy(row => row.Website, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.Stratum, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.SourcePath, StringComparer.Ordinal)
                .ToArray());
    }

    private static bool IsReady(string disposition) =>
        string.Equals(disposition, "Ready", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(disposition, "converted", StringComparison.OrdinalIgnoreCase);

    private static bool IsCorrect(ConfidenceHumanLabel? label) =>
        label is ConfidenceHumanLabel.Correct or
        ConfidenceHumanLabel.MostlyComplete;
}
