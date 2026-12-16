using WebsiteMarkdownExtractor.Reporting;
using System.Text.Json;

namespace WebsiteMarkdownExtractor.Tests.Reporting;

public sealed class ConfidenceCalibrationServiceTests
{
    private readonly ConfidenceCalibrationService _service = new();

    [Fact]
    public void SplitIsDeterministicAndStableAcrossCalls()
    {
        var first = _service.SplitFor("historical-prose", "L:\\999 - Websites\\CoC\\churchofchrist\\article088.htm");
        var second = _service.SplitFor("historical-prose", "L:\\999 - Websites\\CoC\\churchofchrist\\article088.htm");

        Assert.Equal(first, second);
        Assert.Contains(first, new[] { "tuning", "held-out" });
    }

    [Fact]
    public void BuildManifestReportsTuningAndHeldOutCounts()
    {
        var rows = Enumerable.Range(1, 96)
            .Select(index => new ConfidenceCalibrationRow(
                $"site-{index % 24}/page-{index:D3}.html",
                new string((char)('a' + index % 26), 64),
                $"site-{index % 24}",
                $"stratum-{index % 8}",
                _service.SplitFor($"stratum-{index % 8}", $"site-{index % 24}/page-{index:D3}.html"),
                null,
                0.68,
                "Ready"))
            .ToArray();

        var manifest = _service.BuildManifest(rows);
        var metrics = _service.Calculate(rows);

        Assert.Equal("confidence-calibration-v1", manifest.ManifestVersion);
        Assert.Equal("20261215", manifest.SamplingSeed);
        Assert.Equal(96, manifest.TargetRows);
        Assert.Equal(96, manifest.Rows.Count);
        Assert.Equal(manifest.TuningRows, metrics.TuningRows);
        Assert.Equal(manifest.HeldOutRows, metrics.HeldOutRows);
        Assert.True(manifest.TuningRows > 0);
        Assert.True(manifest.HeldOutRows > 0);
    }

    [Fact]
    public void MetricsDistinguishFalsePositivesFalseNegativesAndUnlabeledRows()
    {
        var rows = new[]
        {
            Row("ready-wrong", "Ready", ConfidenceHumanLabel.MissingContent),
            Row("ready-correct", "Ready", ConfidenceHumanLabel.Correct),
            Row("review-correct", "NeedsReview", ConfidenceHumanLabel.Correct),
            Row("rejected-correct", "Rejected", ConfidenceHumanLabel.Correct),
            Row("unlabeled", "Ready", null)
        };

        var metrics = _service.Calculate(rows);

        Assert.Equal(1, metrics.FalsePositives);
        Assert.Equal(2, metrics.FalseNegatives);
        Assert.Equal(1, metrics.UnlabeledRows);
        Assert.Equal(4, metrics.LabeledRows);
    }

    [Fact]
    public void HeldOutLabelsNeverParticipateInBuildWithoutExplicitLabeling()
    {
        var rows = Enumerable.Range(1, 96)
            .Select(index => Row(
                $"page-{index}.html",
                "Ready",
                null,
                split: _service.SplitFor($"stratum-{index % 8}", $"page-{index}.html")))
            .ToArray();

        var metrics = _service.Calculate(rows);

        Assert.Equal(0, metrics.LabeledRows);
        Assert.Equal(96, metrics.UnlabeledRows);
        Assert.Equal(0, metrics.FalsePositives);
        Assert.Equal(0, metrics.FalseNegatives);
    }

    [Fact]
    public void SavedCalibrationManifestIsBalancedAndUnlabeled()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        string? manifestPath = null;
        while (current is not null)
        {
            var candidate = Path.Combine(
                current.FullName,
                "docs",
                "Confidence-Calibration-Sample-v1.1.json");
            if (File.Exists(candidate))
            {
                manifestPath = candidate;
                break;
            }
            current = current.Parent;
        }

        Assert.NotNull(manifestPath);
        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath!));
        var root = document.RootElement;
        Assert.Equal("confidence-calibration-v1", root.GetProperty("manifest_version").GetString());
        Assert.Equal("20261215", root.GetProperty("sampling_seed").GetString());
        Assert.Equal(96, root.GetProperty("target_rows").GetInt32());
        Assert.Equal(64, root.GetProperty("tuning_rows").GetInt32());
        Assert.Equal(32, root.GetProperty("held_out_rows").GetInt32());

        var rows = root.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(96, rows.Length);
        Assert.All(rows, row =>
        {
            Assert.StartsWith(
                @"L:\",
                row.GetProperty("source_path").GetString()!,
                StringComparison.OrdinalIgnoreCase);
            Assert.Equal(64, row.GetProperty("source_hash").GetString()!.Length);
            Assert.Equal(JsonValueKind.Null, row.GetProperty("human_label").ValueKind);
        });

        var strata = rows
            .GroupBy(row => row.GetProperty("stratum").GetString())
            .ToDictionary(group => group.Key!, group => group.Count());
        Assert.Equal(8, strata.Count);
        Assert.All(strata.Values, count => Assert.Equal(12, count));

        Assert.Equal(64, rows.Count(row =>
            row.GetProperty("split").GetString() == "tuning"));
        Assert.Equal(32, rows.Count(row =>
            row.GetProperty("split").GetString() == "held-out"));
    }

    private static ConfidenceCalibrationRow Row(
        string sourcePath,
        string disposition,
        ConfidenceHumanLabel? label,
        string split = "tuning") =>
        new(
            sourcePath,
            new string('a', 64),
            "example.org",
            "historical-prose",
            split,
            label,
            0.68,
            disposition);
}
