using WebsiteMarkdownExtractor.Commands;

namespace WebsiteMarkdownExtractor.Tests.Commands;

public sealed class ExplainCommandTests
{
    [Fact]
    public async Task ExplainConfiguredArticleWritesHumanReadableReportOnly()
    {
        using var fixture = new ExplainFixture();
        var before = Snapshot(fixture.Root);
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = await new ExplainCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--config", fixture.ConfigPath,
                "--page", "church.example/articles/baptism.html"
            },
            output,
            error);

        Assert.Equal(0, exitCode);
        Assert.Empty(error.ToString());
        var text = output.ToString();
        Assert.Contains("Page Explanation", text);
        Assert.Contains("Website:", text);
        Assert.Contains("Source-relative path:", text);
        Assert.Contains("Matched rule:", text);
        Assert.Contains("Configuration precedence:", text);
        Assert.Contains("Template ID:", text);
        Assert.Contains("Candidate content containers:", text);
        Assert.Contains("Selected title:", text);
        Assert.Contains("Title source:", text);
        Assert.Contains("Exclusions:", text);
        Assert.Contains("Error-page evidence:", text);
        Assert.Contains("Extraction confidence:", text);
        Assert.Contains("Proposed output filename:", text);
        Assert.Contains("Collision resolution:", text);
        Assert.Contains("Rerun state:", text);
        Assert.Contains("Warnings:", text);
        Assert.Equal(before, Snapshot(fixture.Root));
    }

    [Fact]
    public async Task ExplainRejectsMissingPage()
    {
        using var fixture = new ExplainFixture();
        var error = new StringWriter();

        var exitCode = await new ExplainCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--config", fixture.ConfigPath,
                "--page", "church.example/missing.html"
            },
            new StringWriter(),
            error);

        Assert.Equal(1, exitCode);
        Assert.Contains("Page was not found", error.ToString());
    }

    [Fact]
    public async Task ExplainRejectsInvalidArguments()
    {
        var error = new StringWriter();

        var exitCode = await new ExplainCommand().RunAsync(
            new[] { "--source", "source", "--page", "page.html" },
            new StringWriter(),
            error);

        Assert.Equal(2, exitCode);
        Assert.Contains("explain --source", error.ToString());
    }

    [Fact]
    public async Task ExplainHeuristicPageDoesNotCreateOutput()
    {
        using var fixture = new ExplainFixture();
        File.WriteAllText(
            Path.Combine(fixture.SourceRoot, "church.example", "heuristic.html"),
            """
            <!doctype html>
            <html>
              <head><title>Heuristic Page</title></head>
              <body>
                <main><article><h1>Heuristic Page</h1>
                  <p>This synthetic paragraph provides enough ordinary content for explain mode to inspect heuristically.</p>
                </article></main>
              </body>
            </html>
            """);
        var before = Snapshot(fixture.Root);
        var output = new StringWriter();

        var exitCode = await new ExplainCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--config", fixture.ConfigPath,
                "--page", "church.example/heuristic.html"
            },
            output,
            new StringWriter());

        Assert.Equal(0, exitCode);
        Assert.Equal(before, Snapshot(fixture.Root));
        Assert.Contains("Disposition:", output.ToString());
        Assert.Contains("Disposition reason:", output.ToString());
        Assert.Contains("Processing state:", output.ToString());
    }

    [Fact]
    public async Task ExplainAmbiguousOrReviewCaseRemainsVisible()
    {
        using var fixture = new ExplainFixture();
        var shortFile = Path.Combine(
            fixture.SourceRoot,
            "church.example",
            "short.html");
        File.WriteAllText(
            shortFile,
            "<!doctype html><html><head><title>Short</title></head><body><aside>Only chrome.</aside></body></html>");

        var output = new StringWriter();
        var exitCode = await new ExplainCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--config", fixture.ConfigPath,
                "--page", "church.example/short.html"
            },
            output,
            new StringWriter());

        Assert.Equal(0, exitCode);
        Assert.Contains("Extraction confidence:", output.ToString());
        Assert.Contains("Warnings:", output.ToString());
        Assert.Contains("Rerun state:", output.ToString());
    }

    [Fact]
    public async Task ExplainCancellationReturnsCancellationStatus()
    {
        using var fixture = new ExplainFixture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var exitCode = await new ExplainCommand().RunAsync(
            new[]
            {
                "--source", fixture.SourceRoot,
                "--config", fixture.ConfigPath,
                "--page", "church.example/articles/baptism.html"
            },
            new StringWriter(),
            new StringWriter(),
            cancellation.Token);

        Assert.Equal(4, exitCode);
    }

    private static IReadOnlyDictionary<string, string> Snapshot(string root)
    {
        var snapshot = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                     .OrderBy(path => path, StringComparer.Ordinal))
        {
            snapshot[Path.GetRelativePath(root, file).Replace('\\', '/')] =
                Convert.ToHexString(File.ReadAllBytes(file));
        }
        return snapshot;
    }

    private sealed class ExplainFixture : IDisposable
    {
        public string Root { get; } =
            Path.Combine(Path.GetTempPath(), $"WebsiteMarkdownExtractor.ExplainTests-{Guid.NewGuid():N}");
        public string SourceRoot { get; }
        public string ConfigPath { get; }

        public ExplainFixture()
        {
            Directory.CreateDirectory(Root);
            SourceRoot = Directory.CreateDirectory(Path.Combine(Root, "source")).FullName;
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
                profiles:
                  articles:
                    contentSelectors:
                      - article
                    titleSelectors:
                      - h1
                    excludeSelectors:
                      - nav
                      - aside
                websites:
                  - name: church.example
                    match:
                      sourceDirectories:
                        - church.example
                    profile: articles
                    output:
                      directoryName: church.example
                """);

            var articles = Directory.CreateDirectory(
                Path.Combine(SourceRoot, "church.example", "articles")).FullName;
            File.WriteAllText(
                Path.Combine(articles, "baptism.html"),
                """
                <!doctype html>
                <html>
                  <head><title>Baptism | Church</title></head>
                  <body>
                    <nav>Home About</nav>
                    <main><article><h1>Baptism</h1>
                      <p>A synthetic article about baptism and its meaning for believers.</p>
                    </article></main>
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
