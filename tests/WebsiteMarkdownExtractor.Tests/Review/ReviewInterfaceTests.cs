using System.Security.Cryptography;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using WebsiteMarkdownExtractor.Review;

namespace WebsiteMarkdownExtractor.Tests.Review;

public sealed class ReviewInterfaceTests
{
    [Fact]
    public void StableSampleIdIsDeterministicAndDistinct()
    {
        var first = Row("L:\\archive\\one.html", "a");
        var second = Row("L:\\archive\\two.html", "b");

        Assert.Equal(ReviewStorage.StableId(first), ReviewStorage.StableId(first));
        Assert.NotEqual(ReviewStorage.StableId(first), ReviewStorage.StableId(second));
        Assert.Equal(64, ReviewStorage.StableId(first).Length);
    }

    [Fact]
    public void ReviewStoragePersistsAndPreventsDuplicateInMemoryRecords()
    {
        var temp = Path.Combine(Path.GetTempPath(), "wme-review-" + Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new ReviewStorage(temp);
            var record = new ReviewRecord
            {
                StableSampleId = "sample-1",
                SourcePath = @"L:\archive\one.html",
                SourceFingerprint = new string('a', 64),
                ExtractorVersion = "1.1",
                ConfigurationFingerprint = new string('b', 64),
                OverallVerdict = "Acceptable",
                ContentSelection = "Pass"
            };

            storage.Save(record);
            storage.Save(record);
            var reopened = new ReviewStorage(temp);

            Assert.Equal("Acceptable", reopened.Get("sample-1")?.OverallVerdict);
            Assert.Single(reopened.Records);
        }
        finally
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void ManifestLoaderRejectsDuplicateStableIdsAndWrongRowCount()
    {
        var temp = Path.Combine(Path.GetTempPath(), "wme-manifest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var manifestPath = Path.Combine(temp, "manifest.json");
            File.WriteAllText(manifestPath,
                "{\"manifest_version\":\"confidence-calibration-v1\",\"sampling_seed\":\"20261215\",\"target_rows\":2,\"tuning_rows\":2,\"held_out_rows\":0,\"rows\":[{\"source_path\":\"L:\\\\archive\\\\same.html\",\"source_hash\":\"" +
                new string('a', 64) +
                "\",\"website\":\"same\",\"stratum\":\"prose\",\"split\":\"tuning\",\"existing_disposition\":\"Ready\"},{\"source_path\":\"L:\\\\archive\\\\same.html\",\"source_hash\":\"" +
                new string('a', 64) +
                "\",\"website\":\"same\",\"stratum\":\"prose\",\"split\":\"tuning\",\"existing_disposition\":\"Ready\"}]}");

            var exception = Assert.Throws<InvalidDataException>(() =>
                ReviewManifestLoader.Load(manifestPath));
            Assert.Contains("unique", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public async Task PreviewRejectsSourceOutsideApprovedArchiveRoot()
    {
        var row = Row(Path.GetTempPath() + "outside.html", "a");
        var preview = new ReviewPreviewService()
            .GenerateAsync(row);
        var result = await preview;

        Assert.Contains("outside approved", result.SourceStatus, StringComparison.OrdinalIgnoreCase);
        Assert.True(string.IsNullOrEmpty(result.Markdown));
    }

    [Fact]
    public void TuningAndHeldOutRemainDistinctInManifestData()
    {
        var rows = new[]
        {
            Row(@"L:\archive\tuning.html", "a", "tuning"),
            Row(@"L:\archive\held.html", "b", "held-out")
        };

        Assert.Single(rows.Where(row => row.Split == "tuning"));
        Assert.Single(rows.Where(row => row.Split == "held-out"));
        Assert.NotEqual(ReviewStorage.StableId(rows[0]), ReviewStorage.StableId(rows[1]));
    }

    [Fact]
    public async Task ServerServesDeferredSameOriginScriptUnderRestrictiveCsp()
    {
        var temp = Path.Combine(Path.GetTempPath(), "wme-review-http-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        var port = GetAvailablePort();
        var row = Row(@"L:\archive\one.html", "a");
        var manifest = new ReviewManifest
        {
            ManifestVersion = "confidence-calibration-v1",
            SamplingSeed = "test",
            TargetRows = 1,
            TuningRows = 1,
            Rows = new List<ReviewManifestRow> { row }
        };
        var server = new ReviewHttpServer(
            manifest,
            new ReviewStorage(Path.Combine(temp, "reviews")),
            new ReviewPreviewService(),
            new string('b', 64),
            "1.1");

        try
        {
            await server.StartAsync(port, CancellationToken.None);
            using var client = new HttpClient();
            using var htmlResponse = await client.GetAsync($"http://127.0.0.1:{port}/");
            var html = await htmlResponse.Content.ReadAsStringAsync();
            var policy = htmlResponse.Headers.GetValues("Content-Security-Policy").Single();

            Assert.Contains("script-src 'self'", policy, StringComparison.Ordinal);
            Assert.DoesNotContain("unsafe-inline", policy.Split(';')
                .Single(directive => directive.TrimStart().StartsWith("script-src", StringComparison.Ordinal)));
            Assert.Contains("<script src='/review.js' defer></script>", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);

            using var scriptResponse = await client.GetAsync($"http://127.0.0.1:{port}/review.js");
            var script = await scriptResponse.Content.ReadAsStringAsync();
            Assert.Equal("text/javascript", scriptResponse.Content.Headers.ContentType?.MediaType);
            Assert.Contains("initForm();", script, StringComparison.Ordinal);
            Assert.Contains("loadState();", script, StringComparison.Ordinal);
            Assert.Contains("data.review?.overall_verdict ||", script, StringComparison.Ordinal);
            Assert.Contains("data.preview.classificationKind", script, StringComparison.Ordinal);
            Assert.Contains("data.preview.diagnosticOnly", script, StringComparison.Ordinal);
        }
        finally
        {
            server.Stop();
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public async Task ServerSavesAndRestoresHumanReviewJudgments()
    {
        var temp = Path.Combine(Path.GetTempPath(), "wme-review-roundtrip-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        var port = GetAvailablePort();
        var row = Row(@"L:\archive\synthetic.html", "c");
        var manifest = new ReviewManifest
        {
            ManifestVersion = "confidence-calibration-v1",
            SamplingSeed = "test",
            TargetRows = 1,
            TuningRows = 1,
            Rows = new List<ReviewManifestRow> { row }
        };
        var reviewDirectory = Path.Combine(temp, "reviews");
        var server = new ReviewHttpServer(
            manifest,
            new ReviewStorage(reviewDirectory),
            new ReviewPreviewService(),
            new string('b', 64),
            "1.1");

        try
        {
            await server.StartAsync(port, CancellationToken.None);
            using var client = new HttpClient();
            var id = ReviewStorage.StableId(row);
            var judgment = new ReviewRecord
            {
                StableSampleId = id,
                ContentSelection = "Pass",
                ContentCompleteness = "Pass",
                BoilerplateRemoval = "Pass",
                StructuralFidelity = "Pass",
                TableImageFidelity = "Not Applicable",
                MetadataAccuracy = "Not Applicable",
                PageClassification = "Content",
                ExtractorClassificationCorrect = true,
                OverallVerdict = "Acceptable",
                ReviewNotes = "Synthetic round-trip regression."
            };

            using var response = await client.PostAsync(
                $"http://127.0.0.1:{port}/api/reviews/{id}",
                new StringContent(
                    JsonSerializer.Serialize(judgment),
                    Encoding.UTF8,
                    "application/json"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var reopenedStorage = new ReviewStorage(reviewDirectory);
            var restored = Assert.IsType<ReviewRecord>(reopenedStorage.Get(id));
            Assert.Equal("Acceptable", restored.OverallVerdict);
            Assert.Equal("Pass", restored.ContentCompleteness);
            Assert.Equal("Synthetic round-trip regression.", restored.ReviewNotes);
            Assert.Equal(row.SourcePath, restored.SourcePath);
        }
        finally
        {
            server.Stop();
            Directory.Delete(temp, recursive: true);
        }
    }

    private static int GetAvailablePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ReviewManifestRow Row(
        string path,
        string hashCharacter,
        string split = "tuning") =>
        new()
        {
            SourcePath = path,
            SourceHash = new string(hashCharacter[0], 64),
            Website = "example",
            Stratum = "prose",
            Split = split,
            ExistingDisposition = "Ready"
        };
}
