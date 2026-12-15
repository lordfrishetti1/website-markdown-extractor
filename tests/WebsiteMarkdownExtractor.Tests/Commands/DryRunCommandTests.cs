using WebsiteMarkdownExtractor.Commands;

namespace WebsiteMarkdownExtractor.Tests.Commands;

public sealed class DryRunCommandTests
{
    [Fact]
    public async Task DryRunProducesReportsAndStateButNoConvertedMarkdown()
    {
        using var fixture = new DryRunFixture();
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = await new DryRunCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--output", fixture.OutputRoot,
                "--config", fixture.ConfigPath
            },
            output,
            error);

        Assert.Equal(0, exitCode);
        Assert.Empty(error.ToString());
        Assert.Contains("Dry-run mode", output.ToString());
        Assert.Contains("dry-run-state.json", output.ToString());
        Assert.True(File.Exists(Path.Combine(
            fixture.OutputRoot, ".extractor", "dry-run-state.json")));
        Assert.True(File.Exists(Path.Combine(
            fixture.OutputRoot, ".extractor", "collection-report.json")));
        Assert.True(File.Exists(Path.Combine(
            fixture.OutputRoot, "church.example", ".extractor", "conversion-report.md")));

        var markdown = Directory.EnumerateFiles(
                fixture.OutputRoot,
                "*.md",
                SearchOption.AllDirectories)
            .Where(path => !path.Contains(
                $"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase));
        Assert.Empty(markdown);
    }

    [Fact]
    public async Task DryRunRejectsInvalidArguments()
    {
        var error = new StringWriter();

        var exitCode = await new DryRunCommand().RunAsync(
            new[] { "--source", "source", "--output", "output" },
            new StringWriter(),
            error);

        Assert.Equal(2, exitCode);
        Assert.Contains("dry-run --source", error.ToString());
    }

    [Fact]
    public async Task DryRunRejectsInvalidConfigurationBeforeWritingReports()
    {
        using var fixture = new DryRunFixture();
        File.WriteAllText(fixture.ConfigPath, "configVersion: 1\ndefaults:\n  outputMode: invalid\n");

        var exitCode = await new DryRunCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--output", fixture.OutputRoot,
                "--config", fixture.ConfigPath
            },
            new StringWriter(),
            new StringWriter());

        Assert.Equal(1, exitCode);
        Assert.False(Directory.Exists(fixture.OutputRoot));
    }

    [Fact]
    public async Task DryRunCancellationReturnsCancellationStatus()
    {
        using var fixture = new DryRunFixture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var exitCode = await new DryRunCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--output", fixture.OutputRoot,
                "--config", fixture.ConfigPath
            },
            new StringWriter(),
            new StringWriter(),
            cancellation.Token);

        Assert.Equal(4, exitCode);
    }

    [Fact]
    public async Task DryRunPreservesExistingMarkdownAndReportsMissingSource()
    {
        using var fixture = new DryRunFixture();
        Directory.CreateDirectory(Path.Combine(fixture.OutputRoot, "church.example"));
        var existingMarkdown = Path.Combine(
            fixture.OutputRoot,
            "church.example",
            "Old Page.md");
        Directory.CreateDirectory(Path.GetDirectoryName(existingMarkdown)!);
        File.WriteAllText(existingMarkdown, "human-owned content");
        var manifestDirectory = Path.Combine(
            fixture.OutputRoot,
            "church.example",
            ".extractor");
        Directory.CreateDirectory(manifestDirectory);
        File.WriteAllText(
            Path.Combine(manifestDirectory, "manifest.json"),
            """
            {
              "manifest_version": "1",
              "extractor_version": "1",
              "source_site": "church.example",
              "output_directory": "church.example",
              "pages": [
                {
                  "source_site": "church.example",
                  "source_html": "missing.html",
                  "sanitized_base_name": "Old Page",
                  "final_filename": "Old Page",
                  "relative_output_path": "church.example/Old Page.md",
                  "source_fingerprint": "abc",
                  "output_fingerprint": "def",
                  "status": "success"
                }
              ],
              "total_discovered_files": 1,
              "total_successful_files": 1,
              "total_skipped_files": 0,
              "total_failed_files": 0,
              "status": "success"
            }
            """);

        var exitCode = await new DryRunCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--output", fixture.OutputRoot,
                "--config", fixture.ConfigPath
            },
            new StringWriter(),
            new StringWriter());

        Assert.Equal(0, exitCode);
        Assert.Equal("human-owned content", File.ReadAllText(existingMarkdown));
        var state = File.ReadAllText(Path.Combine(
            fixture.OutputRoot, ".extractor", "dry-run-state.json"));
        Assert.Contains("SOURCE-MISSING", state);
    }

    [Fact]
    public async Task DryRunReportsCollisionAsResolvedWhenTitlesCollide()
    {
        using var fixture = new DryRunFixture();
        var site = Path.Combine(fixture.SourceRoot, "church.example");
        File.WriteAllText(
            Path.Combine(site, "one.html"),
            SyntheticPage("Shared", "one"));
        File.WriteAllText(
            Path.Combine(site, "two.html"),
            SyntheticPage("Shared", "two"));

        var exitCode = await new DryRunCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--output", fixture.OutputRoot,
                "--config", fixture.ConfigPath
            },
            new StringWriter(),
            new StringWriter());

        Assert.Equal(0, exitCode);
        var state = File.ReadAllText(Path.Combine(
            fixture.OutputRoot, ".extractor", "dry-run-state.json"));
        Assert.Contains("collision", state, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(".md.md", state, StringComparison.OrdinalIgnoreCase);
        var conversionCsv = File.ReadAllText(Path.Combine(
            fixture.OutputRoot,
            "church.example",
            ".extractor",
            "conversion-report.csv"));
        Assert.DoesNotContain(".md.md", conversionCsv, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DryRunPopulatesContentAndSelectionDiagnostics()
    {
        using var fixture = new DryRunFixture();

        var exitCode = await new DryRunCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--output", fixture.OutputRoot,
                "--config", fixture.ConfigPath
            },
            new StringWriter(),
            new StringWriter());

        Assert.Equal(0, exitCode);
        var json = File.ReadAllText(Path.Combine(
            fixture.OutputRoot,
            "church.example",
            ".extractor",
            "conversion-report.json"));

        Assert.Contains("\"meaningful_character_count\"", json);
        Assert.Contains("\"meaningful_word_count\"", json);
        Assert.Contains("\"confidence\"", json);
        Assert.Contains("\"content_selector_or_method\"", json);
        Assert.Contains("\"error_page_status\"", json);
        using var document = System.Text.Json.JsonDocument.Parse(json);
        var pages = document.RootElement.GetProperty("pages").EnumerateArray().ToArray();
        Assert.NotEmpty(pages);
        Assert.Contains(pages, page =>
            page.TryGetProperty("meaningful_character_count", out var characters) &&
            characters.GetInt32() > 0);
        Assert.Contains(pages, page =>
            page.TryGetProperty("meaningful_word_count", out var words) &&
            words.GetInt32() > 0);

        var state = File.ReadAllText(Path.Combine(
            fixture.OutputRoot, ".extractor", "dry-run-state.json"));
        Assert.Contains("\"meaningful_character_count\"", state);
        Assert.Contains("\"meaningful_word_count\"", state);
    }

    [Fact]
    public async Task CollisionNamesContainExactlyOneMarkdownExtension()
    {
        using var fixture = new DryRunFixture();
        var site = Path.Combine(fixture.SourceRoot, "church.example");
        File.WriteAllText(
            Path.Combine(site, "index.html"),
            SyntheticPage("HANDLING DEBT - 032700-a.md", "one"));
        File.WriteAllText(
            Path.Combine(site, "two.html"),
            SyntheticPage("HANDLING DEBT - 032700-a.md", "two"));

        var exitCode = await new DryRunCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--output", fixture.OutputRoot,
                "--config", fixture.ConfigPath
            },
            new StringWriter(),
            new StringWriter());

        Assert.Equal(0, exitCode);
        var state = File.ReadAllText(Path.Combine(
            fixture.OutputRoot, ".extractor", "dry-run-state.json"));
        Assert.DoesNotContain(".md.md", state, StringComparison.OrdinalIgnoreCase);

        foreach (var line in state.Split('\n'))
        {
            if (line.Contains("\"final_filename\"", StringComparison.Ordinal))
            {
                Assert.EndsWith(".md\",", line.TrimEnd(), StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(".md.md", line, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    private static string SyntheticPage(string title, string body) => $$"""
        <!doctype html>
        <html>
          <head><title>{{title}}</title></head>
          <body>
            <main><article><h1>{{title}}</h1><p>{{body}} synthetic content with enough text.</p></article></main>
          </body>
        </html>
        """;

    private sealed class DryRunFixture : IDisposable
    {
        public string Root { get; } =
            Path.Combine(Path.GetTempPath(), $"WebsiteMarkdownExtractor.DryRunTests-{Guid.NewGuid():N}");
        public string SourceRoot { get; }
        public string OutputRoot { get; }
        public string ConfigPath { get; }

        public DryRunFixture()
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

            var site = Directory.CreateDirectory(Path.Combine(SourceRoot, "church.example")).FullName;
            File.WriteAllText(Path.Combine(site, "index.html"), SyntheticPage("Welcome", "welcome"));
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
