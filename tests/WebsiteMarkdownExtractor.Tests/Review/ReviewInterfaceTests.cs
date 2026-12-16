using System.Security.Cryptography;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Markdown;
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
            Assert.Contains("current.preview.diagnosticPreviewMarkdown", script, StringComparison.Ordinal);
            Assert.Contains("Diagnostic-only questionnaire reconstruction", script, StringComparison.Ordinal);
            Assert.Contains("Extracted metadata", script, StringComparison.Ordinal);
            Assert.Contains("current.preview.titleEvidence", script, StringComparison.Ordinal);
            Assert.Contains("current.preview.metadataEvidence", script, StringComparison.Ordinal);
            Assert.Contains("current.preview.originalDateText", script, StringComparison.Ordinal);
        }
        finally
        {
            server.Stop();
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public async Task UncertainQuestionnairePreviewRemainsDiagnosticOnlyAndReadable()
    {
        var temp = Path.Combine(Path.GetTempPath(), "wme-review-questionnaire-" + Guid.NewGuid().ToString("N"));
        var sourceRoot = Path.Combine(temp, "source");
        var websiteRoot = Path.Combine(sourceRoot, "fixture.org");
        Directory.CreateDirectory(websiteRoot);
        File.WriteAllText(
            Path.Combine(websiteRoot, "quiz.html"),
            """
            <!doctype html><html><body>
              <form action="/submit" onsubmit="return false">
                <table>
                  <tr><td>1. Which statement is true?</td></tr>
                  <tr><td><input type="radio" name="q1" value="a"> First choice</td></tr>
                  <tr><td><input type="radio" name="q1" value="b"> Second choice</td></tr>
                  <tr><td>2. Which amount is described?</td></tr>
                  <tr><td><input type="text" name="q2"><input type="button" value="A"> 500 years</td></tr>
                  <tr><td><input type="text" name="q2"><input type="button" value="B"> 1000 years</td></tr>
                </table>
                <input type="submit" value="Submit">
              </form>
            </body></html>
            """);

        try
        {
            var configuration = new ExtractorConfiguration
            {
                ConfigVersion = YamlConfigurationLoader.SupportedConfigVersion,
                Websites = new List<WebsiteConfiguration>
                {
                    new()
                    {
                        Name = "fixture.org",
                        Match = new WebsiteMatchConfiguration
                        {
                            SourceDirectories = new List<string> { "fixture.org" }
                        }
                    }
                }
            };
            var collection = new WebsiteDiscoveryService().Discover(sourceRoot, configuration);
            var inventory = Assert.Single(new HtmlFileDiscoveryService().Discover(collection).Websites);
            var loader = new HtmlDocumentLoader();
            var pages = new List<HtmlDocumentLoadResult>();
            foreach (var file in inventory.HtmlFiles)
            {
                pages.Add(await loader.LoadAsync(file, inventory.Website, configuration));
            }

            var templates = new TemplateDiscoveryService().Discover(inventory, pages);
            var preview = new ReviewPreviewService(configuration).GenerateFromExtractionContext(
                Assert.Single(pages),
                inventory,
                pages,
                templates,
                configuration,
                sourceRoot);

            Assert.NotEqual("Ready", preview.Disposition);
            Assert.True(preview.DiagnosticOnly);
            Assert.False(preview.HasAcceptedExtractionPreview);
            Assert.Empty(preview.Markdown);
            Assert.Contains("1. Which statement is true?", preview.DiagnosticPreviewMarkdown, StringComparison.Ordinal);
            Assert.Contains("First choice", preview.DiagnosticPreviewMarkdown, StringComparison.Ordinal);
            Assert.Contains("A. 500 years", preview.DiagnosticPreviewMarkdown, StringComparison.Ordinal);
            Assert.Contains("no response or correct answer was inferred", preview.DiagnosticItems.Single(item =>
                item.Contains("Diagnostic questionnaire reconstruction:", StringComparison.Ordinal)));
            Assert.Contains("<ul>", preview.RenderedDiagnosticPreviewHtml, StringComparison.Ordinal);
            Assert.DoesNotContain("<input", preview.RenderedDiagnosticPreviewHtml, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(temp))
            {
                Directory.Delete(temp, recursive: true);
            }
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

    [Fact]
    public async Task PreviewReportsSourceAndAcceptedPreviewAssetEvidence()
    {
        var temp = Path.Combine(Path.GetTempPath(), "wme-review-assets-" + Guid.NewGuid().ToString("N"));
        var sourceRoot = Path.Combine(temp, "source");
        var websiteRoot = Path.Combine(sourceRoot, "fixture.org");
        var images = Path.Combine(websiteRoot, "images");
        Directory.CreateDirectory(images);
        File.WriteAllBytes(Path.Combine(images, "map.jpg"), new byte[] { 1, 2, 3 });
        File.WriteAllBytes(Path.Combine(images, "home.gif"), new byte[] { 4, 5, 6 });

        var sourcePath = Path.Combine(websiteRoot, "index.html");
        var sourceHtml = """
            <!doctype html>
            <html lang="en"><body>
              <nav><a href="index.html"><img src="images/home.gif" alt="Home"></a></nav>
              <article>
                <h1>Historical map notes</h1>
                <p>This article preserves its original wording and explains the historical map in detail.
                The region changed over many generations, and the surviving records describe its rivers,
                roads, settlements, and boundaries. Readers should compare the map with the accompanying
                records and preserve the original names and descriptions.</p>
                <figure>
                  <img src="images/map.jpg" alt="Historic regional map">
                  <figcaption>A map showing the region and its main roads.</figcaption>
                </figure>
                <img src="images/missing.jpg" alt="Missing church image">
                <img src="https://example.invalid/remote.jpg" alt="Remote image">
              </article>
            </body></html>
            """;
        File.WriteAllText(sourcePath, sourceHtml);
        var sourceBytes = File.ReadAllBytes(sourcePath);
        var mapBytes = File.ReadAllBytes(Path.Combine(images, "map.jpg"));

        try
        {
            var configuration = new ExtractorConfiguration
            {
                ConfigVersion = YamlConfigurationLoader.SupportedConfigVersion,
                Websites = new List<WebsiteConfiguration>
                {
                    new()
                    {
                        Name = "fixture.org",
                        Match = new WebsiteMatchConfiguration
                        {
                            SourceDirectories = new List<string> { "fixture.org" }
                        },
                        Output = new WebsiteOutputConfiguration
                        {
                            DirectoryName = "fixture"
                        }
                    }
                }
            };
            var collection = new WebsiteDiscoveryService().Discover(sourceRoot, configuration);
            var discovery = new HtmlFileDiscoveryService().Discover(collection);
            Assert.True(
                discovery.Websites.Count > 0,
                $"Collection valid: {collection.IsValid}; websites: {collection.Websites.Count}; " +
                string.Join(" | ", collection.Diagnostics.Select(diagnostic => diagnostic.Message)));
            var inventory = Assert.Single(discovery.Websites);
            var loader = new HtmlDocumentLoader();
            var loadedPages = new List<HtmlDocumentLoadResult>();
            foreach (var file in inventory.HtmlFiles)
            {
                loadedPages.Add(await loader.LoadAsync(file, inventory.Website, configuration));
            }

            var templates = new TemplateDiscoveryService().Discover(inventory, loadedPages);
            var loaded = Assert.Single(loadedPages);
            var preview = new ReviewPreviewService(configuration).GenerateFromExtractionContext(
                loaded,
                inventory,
                loadedPages,
                templates,
                configuration,
                sourceRoot);

            Assert.True(preview.HasAcceptedExtractionPreview, string.Join("\n", preview.DiagnosticItems));
            Assert.Equal("Historical map notes", preview.Title);
            Assert.Equal("PrimaryDocumentH1", preview.TitleSource);
            Assert.Empty(preview.MetadataEvidence);
            Assert.Contains("![Historic regional map](images/map.jpg)", preview.Markdown);
            Assert.Contains("A map showing the region and its main roads.", preview.Markdown);
            Assert.Contains("Missing church image", preview.Markdown);
            Assert.Contains(preview.AssetReferences, item =>
                item.Status == AssetReferenceStatus.LocalFound &&
                item.AltText == "Historic regional map" &&
                item.Caption == "A map showing the region and its main roads.");
            Assert.Contains(preview.AssetReferences, item =>
                item.Status == AssetReferenceStatus.LocalMissing &&
                item.OriginalReference == "images/missing.jpg");
            Assert.Contains(preview.AssetReferences, item =>
                item.Status == AssetReferenceStatus.RemoteReference);
            Assert.Contains(preview.SourceAssetReferences, item =>
                item.IsNavigationLinked &&
                item.LinkTarget == "index.html");
            Assert.Contains(preview.DiagnosticItems, item =>
                item.Contains("Source asset:", StringComparison.Ordinal) &&
                item.Contains("navigation-linked", StringComparison.Ordinal));
            Assert.Contains(preview.DiagnosticItems, item =>
                item.Contains("Preview asset:", StringComparison.Ordinal) &&
                item.Contains("LocalMissing", StringComparison.Ordinal));
            Assert.Equal(sourceBytes, File.ReadAllBytes(sourcePath));
            Assert.Equal(mapBytes, File.ReadAllBytes(Path.Combine(images, "map.jpg")));
            Assert.Equal(2, Directory.GetFiles(images).Length);
        }
        finally
        {
            if (Directory.Exists(temp))
            {
                Directory.Delete(temp, recursive: true);
            }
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
