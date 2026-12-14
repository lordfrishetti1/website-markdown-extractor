using WebsiteMarkdownExtractor.Commands;

namespace WebsiteMarkdownExtractor.Tests.Commands;

public sealed class AnalyzeCommandTests
{
    [Fact]
    public async Task AnalyzeWritesNothingAndReportsSyntheticCollection()
    {
        using var fixture = new AnalyzeFixture();
        var before = Snapshot(fixture.Root);
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = await new AnalyzeCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--config", fixture.ConfigPath },
            output,
            error);

        var after = Snapshot(fixture.Root);
        Assert.Equal(0, exitCode);
        Assert.Empty(error.ToString());
        Assert.Contains("Analyze mode", output.ToString());
        Assert.Contains("Websites discovered:", output.ToString());
        Assert.Contains("HTML files discovered:", output.ToString());
        Assert.Contains("Templates discovered:", output.ToString());
        Assert.Equal(before, after);
        Assert.False(Directory.Exists(Path.Combine(fixture.SourceRoot, ".extractor")));
        Assert.Empty(Directory.EnumerateFiles(fixture.Root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task AnalyzeRejectsInvalidArguments()
    {
        var error = new StringWriter();

        var exitCode = await new AnalyzeCommand().RunAsync(
            new[] { "--source", "archive" },
            new StringWriter(),
            error);

        Assert.Equal(2, exitCode);
        Assert.Contains("analyze --source <path> --config <path>", error.ToString());
    }

    [Fact]
    public async Task AnalyzeRejectsInvalidConfigurationWithoutCreatingOutput()
    {
        using var fixture = new AnalyzeFixture();
        File.WriteAllText(fixture.ConfigPath, "configVersion: 1\ndefaults:\n  outputMode: invalid\n");
        var before = Snapshot(fixture.Root);
        var error = new StringWriter();

        var exitCode = await new AnalyzeCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--config", fixture.ConfigPath },
            new StringWriter(),
            error);

        Assert.Equal(1, exitCode);
        Assert.Contains("outputMode", error.ToString());
        Assert.Equal(before, Snapshot(fixture.Root));
    }

    [Fact]
    public async Task AnalyzeCancellationReturnsCancellationStatus()
    {
        using var fixture = new AnalyzeFixture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var exitCode = await new AnalyzeCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter(),
            cancellation.Token);

        Assert.Equal(4, exitCode);
    }

    [Fact]
    public async Task AnalyzeMissingSourceReturnsFailureWithoutModification()
    {
        using var fixture = new AnalyzeFixture();
        var missing = Path.Combine(fixture.Root, "missing-source");
        var before = Snapshot(fixture.Root);
        var error = new StringWriter();

        var exitCode = await new AnalyzeCommand().RunAsync(
            new[] { "--source", missing, "--config", fixture.ConfigPath },
            new StringWriter(),
            error);

        Assert.Equal(1, exitCode);
        Assert.Contains("Source root must exist", error.ToString());
        Assert.Equal(before, Snapshot(fixture.Root));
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

    private sealed class AnalyzeFixture : IDisposable
    {
        public string Root { get; } =
            Path.Combine(Path.GetTempPath(), $"WebsiteMarkdownExtractor.AnalyzeTests-{Guid.NewGuid():N}");
        public string SourceRoot { get; }
        public string ConfigPath { get; }

        public AnalyzeFixture()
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
                websites:
                  - name: church.example
                    match:
                      sourceDirectories:
                        - church.example
                    output:
                      directoryName: church.example
                """);

            var site = Directory.CreateDirectory(Path.Combine(SourceRoot, "church.example")).FullName;
            File.WriteAllText(
                Path.Combine(site, "index.html"),
                """
                <!doctype html>
                <html>
                  <head><title>Welcome</title></head>
                  <body>
                    <header><nav>Home</nav></header>
                    <main><article><h1>Welcome</h1><p>Synthetic content for analysis.</p></article></main>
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
