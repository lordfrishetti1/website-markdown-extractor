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
    public async Task DryRunAndExtractAgreePerPageAndSecondExtractionDoesNotRewrite()
    {
        using var fixture = new AcceptanceFixture();

        var dryOutput = Path.Combine(fixture.Root, "disposable-dry");
        var extractOutput = Path.Combine(fixture.Root, "disposable-extract");
        Assert.Equal(0, await new DryRunCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--output", dryOutput, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter()));
        Assert.Equal(0, await new ExtractCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--output", extractOutput, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter()));

        var dryJson = ParseReport(dryOutput, "church.example");
        var extractJson = ParseReport(extractOutput, "church.example");
        var dryPages = dryJson.GetProperty("pages").EnumerateArray()
            .ToDictionary(page => page.GetProperty("relative_source_path").GetString()!, page => page,
                StringComparer.OrdinalIgnoreCase);
        var extractPages = extractJson.GetProperty("pages").EnumerateArray()
            .ToDictionary(page => page.GetProperty("relative_source_path").GetString()!, page => page,
                StringComparer.OrdinalIgnoreCase);

        Assert.Equal(dryPages.Count, extractPages.Count);
        foreach (var (sourcePath, dryPage) in dryPages)
        {
            Assert.True(extractPages.TryGetValue(sourcePath, out var extractPage));
            Assert.Equal(
                NormalizeDisposition(dryPage.GetProperty("status").GetString()),
                NormalizeDisposition(extractPage.GetProperty("status").GetString()));
        }

        var markdownFiles = Directory.EnumerateFiles(
                Path.Combine(extractOutput, "church.example"),
                "*.md",
                SearchOption.AllDirectories)
            .Where(path => !path.Contains(
                $"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.Equal(
            dryPages.Values.Count(page =>
                NormalizeDisposition(page.GetProperty("status").GetString()) == "ready"),
            markdownFiles.Length);
        Assert.All(markdownFiles, path =>
        {
            Assert.EndsWith(".md", path, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(".md.md", path, StringComparison.OrdinalIgnoreCase);
        });
        Assert.Equal(
            markdownFiles.Length,
            markdownFiles.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var before = markdownFiles.ToDictionary(path => path, File.ReadAllBytes,
            StringComparer.OrdinalIgnoreCase);
        var timestamps = markdownFiles.ToDictionary(path => path, File.GetLastWriteTimeUtc,
            StringComparer.OrdinalIgnoreCase);

        Assert.Equal(0, await new ExtractCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--output", extractOutput, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter()));

        foreach (var (path, bytes) in before)
        {
            Assert.Equal(bytes, File.ReadAllBytes(path));
            Assert.Equal(timestamps[path], File.GetLastWriteTimeUtc(path));
        }
        Assert.Equal(markdownFiles.Length,
            Directory.EnumerateFiles(Path.Combine(extractOutput, "church.example"), "*.md", SearchOption.TopDirectoryOnly)
                .Count(path => !path.Contains(
                    $"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                    StringComparison.OrdinalIgnoreCase)));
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
    public async Task V11EndToEndAcceptancePreservesSourcesAndConverges()
    {
        using var fixture = new AcceptanceFixture();
        var sourceBefore = Snapshot(fixture.SourceRoot);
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
        Assert.Empty(Directory.EnumerateFiles(
            fixture.OutputRoot,
            "*.md",
            SearchOption.AllDirectories)
            .Where(path => !path.Contains(
                $"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase)));

        Assert.Equal(0, await new ExtractCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--output", fixture.OutputRoot, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter()));

        var markdownFiles = Directory.EnumerateFiles(
                fixture.OutputRoot,
                "*.md",
                SearchOption.AllDirectories)
            .Where(path => !path.Contains(
                $"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.NotEmpty(markdownFiles);
        var firstRun = markdownFiles.ToDictionary(
            path => Path.GetRelativePath(fixture.OutputRoot, path),
            File.ReadAllBytes,
            StringComparer.OrdinalIgnoreCase);

        Assert.Equal(sourceBefore, Snapshot(fixture.SourceRoot));
        Assert.Equal(0, await new ExtractCommand().RunAsync(
            new[] { "--source", fixture.SourceRoot, "--output", fixture.OutputRoot, "--config", fixture.ConfigPath },
            new StringWriter(),
            new StringWriter()));

        var secondRun = Directory.EnumerateFiles(
                fixture.OutputRoot,
                "*.md",
                SearchOption.AllDirectories)
            .Where(path => !path.Contains(
                $"{Path.DirectorySeparatorChar}.extractor{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase))
            .ToDictionary(
                path => Path.GetRelativePath(fixture.OutputRoot, path),
                File.ReadAllBytes,
                StringComparer.OrdinalIgnoreCase);
        Assert.Equal(firstRun, secondRun);
        Assert.Equal(sourceBefore, Snapshot(fixture.SourceRoot));
    }

    [Fact]
    public void HelpAndVersionCommandsReturnSuccessfully()
    {
        Assert.Equal(0, InvokeMain(new[] { "--help" }));
        Assert.Equal(0, InvokeMain(new[] { "--version" }));
    }

    private static System.Text.Json.JsonElement ParseReport(string outputRoot, string website)
    {
        var json = File.ReadAllText(
            Path.Combine(outputRoot, website, ".extractor", "conversion-report.json"));
        using var document = System.Text.Json.JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static string NormalizeDisposition(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return "needs-review";

        if (status.Contains("needs-review", StringComparison.OrdinalIgnoreCase))
            return "needs-review";
        if (status.Contains("rejected", StringComparison.OrdinalIgnoreCase) ||
            status.Contains("skipped", StringComparison.OrdinalIgnoreCase) ||
            status.Contains("source-missing", StringComparison.OrdinalIgnoreCase))
            return "rejected";
        if (status.Contains("converted", StringComparison.OrdinalIgnoreCase) ||
            status.Equals("NEW", StringComparison.OrdinalIgnoreCase) ||
            status.Contains("source-changed", StringComparison.OrdinalIgnoreCase) ||
            status.Contains("unchanged", StringComparison.OrdinalIgnoreCase))
            return "ready";

        return "needs-review";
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
                <main><article><h1>Baptism</h1><p>Synthetic article content for the church website. This substantial historical test passage explains the article subject in complete sentences and preserves enough meaningful context for normal extraction.</p></article></main>
                </body></html>
                """);

            var net = Directory.CreateDirectory(
                Path.Combine(SourceRoot, "example.net")).FullName;
            File.WriteAllText(
                Path.Combine(net, "history.html"),
                """
                <!doctype html>
                <html><head><title>History</title></head><body>
                <main><article><h1>History</h1><p>Synthetic article content for the independent website. This substantial historical test passage explains the article subject in complete sentences and preserves enough meaningful context for normal extraction.</p></article></main>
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
