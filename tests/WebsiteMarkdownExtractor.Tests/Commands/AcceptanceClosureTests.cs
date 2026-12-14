using WebsiteMarkdownExtractor.Commands;

namespace WebsiteMarkdownExtractor.Tests.Commands;

public sealed class AcceptanceClosureTests
{
    [Fact]
    public async Task MultipleSitesStayIsolatedAndProductionLayoutIsApplied()
    {
        using var fixture = new AcceptanceFixture();

        var exitCode = await new ExtractCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--output", fixture.OutputRoot, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter());

        Assert.Equal(0, exitCode);
        Assert.True(Directory.Exists(Path.Combine(fixture.OutputRoot, "church.example")));
        Assert.True(Directory.Exists(Path.Combine(fixture.OutputRoot, "example.net")));
        Assert.False(Directory.Exists(Path.Combine(fixture.OutputRoot, "church.example", "example.net")));

        var churchFiles = Directory.EnumerateFiles(
            Path.Combine(fixture.OutputRoot, "church.example"),
            "*.md",
            SearchOption.TopDirectoryOnly);
        var netFiles = Directory.EnumerateFiles(
            Path.Combine(fixture.OutputRoot, "example.net"),
            "*.md",
            SearchOption.TopDirectoryOnly);
        Assert.NotEmpty(churchFiles);
        Assert.NotEmpty(netFiles);

        var churchText = File.ReadAllText(churchFiles.Single());
        Assert.Contains("source_site:", churchText);
        Assert.Contains("source_html:", churchText);
        Assert.DoesNotContain(@"J:\", churchText);
        Assert.DoesNotContain(fixture.Root.Replace('/', '\\'), churchText);
    }

    [Fact]
    public async Task RepeatedExtractionConvergesWithoutDuplicateOrHumanEditedOutput()
    {
        using var fixture = new AcceptanceFixture();
        var args = new[] { "--source", fixture.SourceRoot, "--output", fixture.OutputRoot, "--config", fixture.ConfigPath };

        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));
        var documentPaths = Directory.EnumerateFiles(
                fixture.OutputRoot,
                "*.md",
                SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var firstRun = documentPaths.ToDictionary(
            path => Path.GetRelativePath(fixture.OutputRoot, path),
            File.ReadAllBytes,
            StringComparer.OrdinalIgnoreCase);

        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));
        var secondRun = Directory.EnumerateFiles(
                fixture.OutputRoot,
                "*.md",
                SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase))
            .ToDictionary(
                path => Path.GetRelativePath(fixture.OutputRoot, path),
                File.ReadAllBytes,
                StringComparer.OrdinalIgnoreCase);

        Assert.Equal(firstRun.Count, secondRun.Count);
        Assert.True(firstRun.Keys.All(secondRun.ContainsKey));
        foreach (var (path, bytes) in firstRun)
            Assert.Equal(bytes, secondRun[path]);

        var chosen = secondRun.Keys.First();
        var chosenPath = Path.Combine(fixture.OutputRoot, chosen);
        File.AppendAllText(chosenPath, "\nHuman work.\n");
        var humanBytes = File.ReadAllBytes(chosenPath);

        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));
        Assert.Equal(humanBytes, File.ReadAllBytes(chosenPath));
    }

    [Fact]
    public async Task DryRunCreatesNoConvertedMarkdownAndAnalyzeCreatesNoWrites()
    {
        using var fixture = new AcceptanceFixture();
        var analyzeBefore = Snapshot(fixture.Root);
        Assert.Equal(0, await new AnalyzeCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter()));
        Assert.Equal(analyzeBefore, Snapshot(fixture.Root));

        Assert.Equal(0, await new DryRunCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--output", fixture.OutputRoot, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter()));

        var convertedMarkdown = Directory.EnumerateFiles(
                fixture.OutputRoot,
                "*.md",
                SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase));
        Assert.Empty(convertedMarkdown);
        Assert.True(File.Exists(Path.Combine(fixture.OutputRoot, ".extractor", "dry-run-state.json")));
    }

    [Fact]
    public async Task MissingSourceAndUnknownOutputRemainNonDestructive()
    {
        using var fixture = new AcceptanceFixture();
        var args = new[] { "--source", fixture.SourceRoot, "--output", fixture.OutputRoot, "--config", fixture.ConfigPath };
        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));

        var churchOutput = Path.Combine(fixture.OutputRoot, "church.example");
        var unknown = Path.Combine(churchOutput, "Unknown Human File.md");
        File.WriteAllText(unknown, "Do not delete.");
        var sourceFile = Path.Combine(fixture.SourceRoot, "church.example", "baptism.html");
        var sourceBefore = File.ReadAllBytes(sourceFile);
        File.Delete(sourceFile);

        Assert.Equal(0, await new ExtractCommand().RunAsync(args, new StringWriter(), new StringWriter()));
        Assert.True(File.Exists(unknown));
        Assert.False(File.Exists(sourceFile));
    }

    [Fact]
    public void HelpAndVersionCommandsReturnSuccessfully()
    {
        Assert.Equal(0, InvokeMain(new[] { "--help" }));
        Assert.Equal(0, InvokeMain(new[] { "--version" }));
    }

    private static int InvokeMain(string[] args)
    {
        var method = typeof(WebsiteMarkdownExtractor.Program).GetMethod(
            "Main",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        return (int)method!.Invoke(null, new object[] { args })!;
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

    private sealed class AcceptanceFixture : IDisposable
    {
        public string Root { get; } =
            Path.Combine(Path.GetTempPath(), $"WebsiteMarkdownExtractor.Acceptance-{Guid.NewGuid():N}");
        public string SourceRoot { get; }
        public string OutputRoot { get; }
        public string ConfigPath { get; }

        public AcceptanceFixture()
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
                  - name: example.net
                    match:
                      sourceDirectories:
                        - example.net
                    output:
                      directoryName: example.net
                """);

            var church = Directory.CreateDirectory(
                Path.Combine(SourceRoot, "church.example")).FullName;
            File.WriteAllText(
                Path.Combine(church, "baptism.html"),
                """
                <!doctype html>
                <html><head><title>Baptism</title></head><body>
                <main><article><h1>Baptism</h1><p>Synthetic article content for the church website.</p></article></main>
                </body></html>
                """);

            var net = Directory.CreateDirectory(
                Path.Combine(SourceRoot, "example.net")).FullName;
            File.WriteAllText(
                Path.Combine(net, "history.html"),
                """
                <!doctype html>
                <html><head><title>History</title></head><body>
                <main><article><h1>History</h1><p>Synthetic article content for the independent website.</p></article></main>
                </body></html>
                """);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
