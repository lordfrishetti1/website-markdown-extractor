using WebsiteMarkdownExtractor.Commands;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Review;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Commands;

public sealed class ExtractCommandTests
{
    [Fact]
    public async Task ExtractWritesSeparateWebsiteMarkdownWithProvenanceAndReports()
    {
        using var fixture = new ExtractFixture();
        var sourceBefore = Snapshot(fixture.SourceRoot);

        var exitCode = await new ExtractCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--output", fixture.OutputRoot, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter());

        Assert.Equal(0, exitCode);
        Assert.Equal(sourceBefore, Snapshot(fixture.SourceRoot));

        var siteDirectory = Path.Combine(fixture.OutputRoot, "church.example");
        Assert.True(File.Exists(Path.Combine(siteDirectory, ".extractor", "manifest.json")));
        Assert.True(File.Exists(Path.Combine(siteDirectory, ".extractor", "conversion-report.json")));
        Assert.True(File.Exists(Path.Combine(fixture.OutputRoot, ".extractor", "collection-manifest.json")));
        Assert.True(File.Exists(Path.Combine(fixture.OutputRoot, ".extractor", "collection-report.json")));

        var markdown = Assert.Single(Directory.EnumerateFiles(
            siteDirectory, "*.md", SearchOption.TopDirectoryOnly));
        var text = File.ReadAllText(markdown);
        Assert.Contains("source_site:", text);
        Assert.Contains("source_html:", text);
        Assert.Contains("output_fingerprint:", text);
        Assert.Contains("Synthetic article", text);

        var reportJson = File.ReadAllText(Path.Combine(
            siteDirectory,
            ".extractor",
            "conversion-report.json"));
        Assert.Contains("\"meaningful_character_count\"", reportJson);
        Assert.Contains("\"meaningful_word_count\"", reportJson);
        Assert.Contains("\"confidence\"", reportJson);
        Assert.Contains("\"content_selector_or_method\"", reportJson);
        using var reportDocument = System.Text.Json.JsonDocument.Parse(reportJson);
        var page = reportDocument.RootElement.GetProperty("pages").EnumerateArray().First();
        Assert.True(page.GetProperty("meaningful_character_count").GetInt32() > 0);
        Assert.True(page.GetProperty("meaningful_word_count").GetInt32() > 0);
        Assert.True(page.GetProperty("confidence").GetDouble() > 0);
        Assert.False(string.IsNullOrWhiteSpace(
            page.GetProperty("content_selector_or_method").GetString()));
    }

    [Fact]
    public async Task LongDocumentContentIsPreservedAndPreviewConversionMatchesExtraction()
    {
        using var fixture = new ExtractFixture();
        var sourcePath = Path.Combine(fixture.SourceRoot, "church.example", "baptism.html");
        File.WriteAllText(
            sourcePath,
            """
            <!doctype html>
            <html><head><title>Long article</title></head><body>
              <header><nav><a href="/home">Home</a><a href="/about">About</a></nav></header>
              <aside class="sidebar"><p>Sidebar promotion and unrelated navigation.</p></aside>
              <main><article id="story" onclick="alert('blocked')">
                <script src="https://remote.example.test/blocked.js"></script>
                <h1>Long article</h1>
                <p>Beginning passage: The account opens with a complete paragraph that establishes the setting and preserves its original wording.</p>
                <p>Case boundary: <strong>FAITH</strong><span>The</span> adjacent words must remain distinct.</p>
                <p>Quotation: “A meaningful quotation remains in its original place,” followed by a citation (Author 12–14).</p>
                <h2>Repeated outline</h2>
                <ol><li>First point with supporting detail.</li><li>Second point with nested structure:
                  <ul><li>Nested detail one.</li><li>Nested detail two.</li></ul>
                </li></ol>
                <ul>
                  <p>Historical outline content without list-item tags.</p>
                  <p><i>Quoted evidence in a legacy list container remains meaningful text.</i></p>
                  <ul><p>Nested legacy outline text is preserved at its original level.</p></ul>
                </ul>
                <table><tbody><tr><td rowspan="2">ANSWER</td><td>First complex table entry with meaningful content.</td></tr>
                  <tr><td>Second complex table entry remains visible in retained HTML.</td></tr></tbody></table>
                <p>Middle passage: This paragraph includes a <a href="https://example.org/source">source link</a> and information that must not disappear during candidate selection.</p>
                <blockquote><p>A longer cited passage is kept intact for comparison.</p></blockquote>
                <p>Ending passage: The final paragraph completes the argument and carries important context through the end of the document.</p>
              </article></main>
              <footer>Copyright 2025. All rights reserved.</footer>
            </body></html>
            """);
        File.WriteAllText(
            Path.Combine(fixture.SourceRoot, "church.example", "navigation.html"),
            """
            <!doctype html><html><body><nav>
              <a href="/one">One</a><a href="/two">Two</a>
              <a href="/three">Three</a><a href="/four">Four</a>
            </nav></body></html>
            """);
        var sourceBefore = Snapshot(fixture.SourceRoot);
        var args = new[]
        {
            "--source", fixture.SourceRoot,
            "--output", fixture.OutputRoot,
            "--config", fixture.ConfigPath
        };

        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));
        Assert.Equal(sourceBefore, Snapshot(fixture.SourceRoot));

        var outputPath = Directory.EnumerateFiles(
                Path.Combine(fixture.OutputRoot, "church.example"),
                "*.md",
                SearchOption.TopDirectoryOnly)
            .Single();
        var extractedDocument = File.ReadAllText(outputPath);
        foreach (var preservedText in new[]
                 {
                     "Beginning passage",
                     "original wording",
                     "FAITH",
                     "adjacent words must remain distinct",
                     "Quotation",
                     "Author 12",
                     "Repeated outline",
                     "Nested detail two",
                     "Historical outline content",
                     "Quoted evidence in a legacy list container",
                     "Nested legacy outline text",
                     "ANSWER",
                     "Second complex table entry remains visible",
                     "Middle passage",
                     "source link",
                     "longer cited passage",
                     "Ending passage",
                     "end of the document"
                 })
        {
            Assert.Contains(preservedText, extractedDocument, StringComparison.OrdinalIgnoreCase);
        }
        Assert.DoesNotContain("Sidebar promotion", extractedDocument, StringComparison.Ordinal);
        Assert.DoesNotContain("Copyright 2025", extractedDocument, StringComparison.Ordinal);

        var configuration = new YamlConfigurationLoader().Load(fixture.ConfigPath);
        var pathSafety = new PathSafetyValidator(fixture.SourceRoot, fixture.OutputRoot);
        var websites = new WebsiteDiscoveryService().Discover(fixture.SourceRoot, configuration);
        var inventory = Assert.Single(new HtmlFileDiscoveryService().Discover(websites, pathSafety).Websites);
        var loader = new HtmlDocumentLoader();
        var pages = new List<HtmlDocumentLoadResult>();
        foreach (var file in inventory.HtmlFiles)
        {
            pages.Add(await loader.LoadAsync(file, inventory.Website, configuration));
        }
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var page = Assert.Single(pages.Where(item =>
            Path.GetFileName(item.SourceRelativePath) == "baptism.html"));
        var reviewPreviewService = new ReviewPreviewService(configuration);
        var preview = reviewPreviewService.GenerateFromExtractionContext(
            page,
            inventory,
            pages,
            templates,
            configuration,
            fixture.SourceRoot);
        Assert.Equal("Ready", preview.Disposition);
        Assert.True(preview.PreviewOnly);
        Assert.True(preview.HasAcceptedExtractionPreview);
        Assert.False(preview.PreviewRequiresReview);
        Assert.Contains("<h1>", preview.RenderedMarkdownHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", preview.RenderedMarkdownHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("https://remote.example.test/blocked.js", preview.RawHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", preview.SourceHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", preview.SourceHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(preview.Markdown, preview.RawMarkdown);
        Assert.NotEqual(preview.RawMarkdown, preview.RenderedMarkdownHtml);
        Assert.Contains(preview.DiagnosticItems, item =>
            item.StartsWith("Content completeness:", StringComparison.Ordinal));
        Assert.Contains(preview.DiagnosticItems, item =>
            item.StartsWith(
                "Sanitization decision: active-content/removed-executable-element:",
                StringComparison.Ordinal));
        Assert.EndsWith(preview.Markdown, extractedDocument.TrimEnd(), StringComparison.Ordinal);
        Assert.Contains(preview.LossLedger, item =>
            item.StartsWith("selected-region-visible-characters:", StringComparison.Ordinal));
        Assert.Contains(preview.LossLedger, item =>
            item.StartsWith("candidate-selection:", StringComparison.Ordinal));
        var converterLoss = Assert.Single(preview.LossLedger.Where(item =>
            item.StartsWith("converter-omitted-word-count:", StringComparison.Ordinal)));
        Assert.Equal("converter-omitted-word-count:0", converterLoss);
        var sanitizationLoss = Assert.Single(preview.LossLedger.Where(item =>
            item.StartsWith("sanitization-omitted-word-count:", StringComparison.Ordinal)));
        Assert.Equal("sanitization-omitted-word-count:0", sanitizationLoss);
        Assert.Contains(preview.LossLedger, item =>
            item.StartsWith("candidate-selection-omitted-words:", StringComparison.Ordinal) &&
            item.Contains("sidebar", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Sidebar promotion", page.Document?.Body?.TextContent);

        var navigationPage = Assert.Single(pages.Where(item =>
            Path.GetFileName(item.SourceRelativePath) == "navigation.html"));
        var nonReadyPreview = reviewPreviewService.GenerateFromExtractionContext(
            navigationPage,
            inventory,
            pages,
            templates,
            configuration,
            fixture.SourceRoot);
        Assert.NotEqual("Ready", nonReadyPreview.Disposition);
        Assert.False(nonReadyPreview.HasAcceptedExtractionPreview);
        Assert.Empty(nonReadyPreview.Markdown);
    }

    [Fact]
    public async Task ErrorPagesAreRejectedAndReviewPreviewLabelsDiagnosticOnlyResults()
    {
        using var fixture = new ExtractFixture();
        var site = Path.Combine(fixture.SourceRoot, "church.example");
        var longProse = string.Join(
            " ",
            Enumerable.Repeat(
                "This article explains how a 404 response differs from ordinary missing-page behavior and why server error pages must be distinguished from historical documents.",
                8));
        File.WriteAllText(
            Path.Combine(site, "baptism.html"),
            $$"""
            <!doctype html><html><head><title>Baptism</title></head><body>
              <main><article><h1>Baptism</h1><p>Synthetic article content with enough meaningful text for extraction. {{longProse}}</p></article></main>
            </body></html>
            """);
        File.WriteAllText(
            Path.Combine(site, "apache-error.html"),
            """
            <!doctype html><html><head><title>404 Not Found</title></head><body>
              <main class="error-page"><h1>Not Found</h1>
                <p>The requested URL was not found on this server.</p>
                <address>Apache/2.4.1 Server</address>
              </main>
            </body></html>
            """);
        File.WriteAllText(
            Path.Combine(site, "redirect.html"),
            """
            <!doctype html><html><head>
              <meta http-equiv="refresh" content="0;url=/replacement">
            </head><body></body></html>
            """);
        File.WriteAllText(
            Path.Combine(site, "uncertain.html"),
            """
            <!doctype html><html><head><title>Notice</title></head><body>
              <p>The requested record may be unavailable in this copy.</p>
            </body></html>
            """);
        File.WriteAllText(
            Path.Combine(site, "error-discussion.html"),
            $$"""
            <!doctype html><html><head><title>Understanding 404 Errors</title></head><body>
              <main><article><h1>Understanding 404 Errors</h1><p>{{longProse}}</p></article></main>
            </body></html>
            """);
        File.WriteAllText(
            fixture.ConfigPath,
            """
            configVersion: 1
            defaults:
              outputMode: flat-per-site
              minimumContentCharacters: 200
              rerunPolicy: changed
              modifiedOutputAction: review
              missingSourceAction: preserve
              lowConfidenceAction: review
              preserveEstablishedNames: true
              deleteMissingOutputs: false
            profiles:
              synthetic-article:
                contentSelectors:
                  - "main article"
            websites:
              - name: church.example
                match:
                  sourceDirectories:
                    - church.example
                profile: synthetic-article
                output:
                  directoryName: church.example
            """);

        var sourceBefore = Snapshot(fixture.SourceRoot);
        var args = new[]
        {
            "--source", fixture.SourceRoot,
            "--output", fixture.OutputRoot,
            "--config", fixture.ConfigPath
        };
        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));
        Assert.Equal(sourceBefore, Snapshot(fixture.SourceRoot));
        var acceptedOutputDirectory = Path.Combine(fixture.OutputRoot, "church.example");
        Dictionary<string, string> SnapshotAcceptedMarkdown() =>
            Directory.EnumerateFiles(acceptedOutputDirectory, "*.md", SearchOption.TopDirectoryOnly)
                .ToDictionary(
                    path => Path.GetRelativePath(acceptedOutputDirectory, path),
                    File.ReadAllText,
                    StringComparer.Ordinal);
        var acceptedMarkdownAfterFirstRun = SnapshotAcceptedMarkdown();
        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));
        Assert.Equal(acceptedMarkdownAfterFirstRun, SnapshotAcceptedMarkdown());
        Assert.Equal(sourceBefore, Snapshot(fixture.SourceRoot));

        var markdownFiles = Directory.EnumerateFiles(
            acceptedOutputDirectory,
            "*.md",
            SearchOption.TopDirectoryOnly).ToArray();
        Assert.Equal(2, markdownFiles.Length);
        var extractedMarkdown = string.Join(
            "\n",
            markdownFiles.Select(File.ReadAllText));
        Assert.Contains("Understanding 404 Errors", extractedMarkdown, StringComparison.Ordinal);
        Assert.DoesNotContain("The requested URL was not found on this server", extractedMarkdown, StringComparison.Ordinal);
        Assert.DoesNotContain("The requested record may be unavailable", extractedMarkdown, StringComparison.Ordinal);

        var configuration = new YamlConfigurationLoader().Load(fixture.ConfigPath);
        var collection = new WebsiteDiscoveryService().Discover(fixture.SourceRoot, configuration);
        var pathSafety = new PathSafetyValidator(fixture.SourceRoot, fixture.OutputRoot);
        var inventory = Assert.Single(
            new HtmlFileDiscoveryService().Discover(collection, pathSafety).Websites);
        var loader = new HtmlDocumentLoader();
        var pages = new List<HtmlDocumentLoadResult>();
        foreach (var file in inventory.HtmlFiles)
            pages.Add(await loader.LoadAsync(file, inventory.Website, configuration));
        var templates = new TemplateDiscoveryService().Discover(inventory, pages);
        var previewService = new ReviewPreviewService(configuration);

        ReviewPreview PreviewFor(string fileName)
        {
            var page = Assert.Single(pages.Where(item =>
                Path.GetFileName(item.SourceRelativePath).Equals(
                    fileName,
                    StringComparison.OrdinalIgnoreCase)));
            return previewService.GenerateFromExtractionContext(
                page,
                inventory,
                pages,
                templates,
                configuration,
                fixture.SourceRoot);
        }

        var errorPreview = PreviewFor("apache-error.html");
        Assert.Equal("ErrorPage", errorPreview.ClassificationKind);
        Assert.Equal("Rejected", errorPreview.Disposition);
        Assert.True(errorPreview.DiagnosticOnly);
        Assert.False(errorPreview.HasAcceptedExtractionPreview);
        Assert.Empty(errorPreview.Markdown);
        Assert.Contains(errorPreview.DiagnosticItems, item =>
            item.Contains("known-server-error-signature", StringComparison.Ordinal));

        var redirectPreview = PreviewFor("redirect.html");
        Assert.Equal("RedirectOnly", redirectPreview.ClassificationKind);
        Assert.Equal("Rejected", redirectPreview.Disposition);
        Assert.True(redirectPreview.DiagnosticOnly);
        Assert.False(redirectPreview.HasAcceptedExtractionPreview);
        Assert.Empty(redirectPreview.Markdown);

        var uncertainPreview = PreviewFor("uncertain.html");
        Assert.Equal("Unknown", uncertainPreview.ClassificationKind);
        Assert.Equal("NeedsReview", uncertainPreview.Disposition);
        Assert.True(uncertainPreview.DiagnosticOnly);
        Assert.False(uncertainPreview.HasAcceptedExtractionPreview);
        Assert.Empty(uncertainPreview.Markdown);

        var articlePreview = PreviewFor("error-discussion.html");
        Assert.Equal("Content", articlePreview.ClassificationKind);
        Assert.NotEqual("Rejected", articlePreview.Disposition);
        Assert.False(articlePreview.DiagnosticOnly);
        Assert.True(articlePreview.HasAcceptedExtractionPreview);
        Assert.Contains("404 response", articlePreview.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExtractSecondRunIsUnchangedAndDoesNotRewriteOwnedOutput()
    {
        using var fixture = new ExtractFixture();
        var args = new[] { "--source", fixture.SourceRoot, "--output", fixture.OutputRoot, "--config", fixture.ConfigPath };
        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));

        var markdown = Directory.EnumerateFiles(
            fixture.OutputRoot, "*.md", SearchOption.AllDirectories)
            .Where(path => !path.Contains(
                $"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase))
            .Single();
        var firstBytes = File.ReadAllBytes(markdown);
        var firstTimestamp = File.GetLastWriteTimeUtc(markdown);

        await Task.Delay(20);
        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));
        Assert.Equal(firstBytes, File.ReadAllBytes(markdown));
        Assert.Equal(firstTimestamp, File.GetLastWriteTimeUtc(markdown));
    }

    [Fact]
    public async Task ExtractProtectsHumanModifiedOutput()
    {
        using var fixture = new ExtractFixture();
        var args = new[] { "--source", fixture.SourceRoot, "--output", fixture.OutputRoot, "--config", fixture.ConfigPath };
        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));

        var markdown = Directory.EnumerateFiles(
            fixture.OutputRoot, "*.md", SearchOption.AllDirectories)
            .Where(path => !path.Contains(
                $"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase))
            .Single();
        File.AppendAllText(markdown, "\nHuman edit.\n");
        var modified = File.ReadAllBytes(markdown);

        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));
        Assert.Equal(modified, File.ReadAllBytes(markdown));
        Assert.Contains("Human edit.", File.ReadAllText(markdown));
    }

    [Fact]
    public async Task ExtractHonorsReviewAndDoesNotWriteNavigationOnlyPage()
    {
        using var fixture = new ExtractFixture();
        var site = Path.Combine(fixture.SourceRoot, "church.example");
        File.WriteAllText(
            Path.Combine(site, "navigation.html"),
            """
            <!doctype html>
            <html><head><title>Navigation</title></head><body>
              <nav>
                <a href="/one">One</a><a href="/two">Two</a>
                <a href="/three">Three</a><a href="/four">Four</a>
              </nav>
            </body></html>
            """);

        var exitCode = await new ExtractCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--output", fixture.OutputRoot, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter());

        Assert.Equal(0, exitCode);
        Assert.False(File.Exists(Path.Combine(
            fixture.OutputRoot,
            "church.example",
            "Navigation.md")));

        var reportJson = File.ReadAllText(Path.Combine(
            fixture.OutputRoot,
            "church.example",
            ".extractor",
            "conversion-report.json"));
        Assert.Contains("navigation.html", reportJson);
        Assert.Contains("\"status\": \"skipped\"", reportJson);
    }

    [Fact]
    public async Task ExtractRejectsUnsafeOutputInsideSource()
    {
        using var fixture = new ExtractFixture();
        var error = new StringWriter();
        var exitCode = await new ExtractCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--output", Path.Combine(fixture.SourceRoot, "output"),
                "--config", fixture.ConfigPath
            },
            new StringWriter(),
            error);

        Assert.Equal(1, exitCode);
        Assert.Contains("Extraction stopped safely", error.ToString());
    }

    private static IReadOnlyDictionary<string, string> Snapshot(string root)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                     .OrderBy(path => path, StringComparer.Ordinal))
        {
            result[Path.GetRelativePath(root, file).Replace('\\', '/')] =
                Convert.ToHexString(File.ReadAllBytes(file));
        }
        return result;
    }

    private sealed class ExtractFixture : IDisposable
    {
        public string Root { get; } =
            Path.Combine(Path.GetTempPath(), $"WebsiteMarkdownExtractor.ExtractTests-{Guid.NewGuid():N}");
        public string SourceRoot { get; }
        public string OutputRoot { get; }
        public string ConfigPath { get; }

        public ExtractFixture()
        {
            Directory.CreateDirectory(Root);
            SourceRoot = Directory.CreateDirectory(Path.Combine(Root, "source")).FullName;
            OutputRoot = Path.Combine(Root, "output");
            ConfigPath = Path.Combine(Root, "extractor.yaml");
            File.WriteAllText(
                ConfigPath,
                """
                configVersion: 1
                defaults:
                  outputMode: flat-per-site
                  minimumContentCharacters: 10
                  rerunPolicy: changed
                  modifiedOutputAction: review
                  missingSourceAction: preserve
                  preserveEstablishedNames: true
                  deleteMissingOutputs: false
                websites:
                  - name: church.example
                    match:
                      sourceDirectories:
                        - church.example
                    output:
                      directoryName: church.example
                """);
            var site = Directory.CreateDirectory(
                Path.Combine(SourceRoot, "church.example")).FullName;
            File.WriteAllText(
                Path.Combine(site, "baptism.html"),
                """
                <!doctype html>
                <html>
                  <head><title>Baptism</title></head>
                  <body>
                    <header><nav>Home About</nav></header>
                    <main><article><h1>Baptism</h1>
                      <p>Synthetic article content with enough meaningful text for extraction.</p>
                    </article></main>
                    <footer>Copyright</footer>
                  </body>
                </html>
                """);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
