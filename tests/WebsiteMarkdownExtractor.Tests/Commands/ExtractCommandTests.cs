using WebsiteMarkdownExtractor.Commands;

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
