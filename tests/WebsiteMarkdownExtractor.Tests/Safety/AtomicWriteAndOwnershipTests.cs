using WebsiteMarkdownExtractor.Manifests;
using WebsiteMarkdownExtractor.Naming;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Safety;

public sealed class AtomicWriteAndOwnershipTests
{
    [Fact]
    public void AtomicWriterWritesAndVerifiesCompleteOutput()
    {
        using var fixture = new OutputFixture();
        var writer = new AtomicOutputWriter(fixture.PathSafety);
        var destination = Path.Combine(fixture.OutputRoot, "church.org", "baptism.md");
        const string content = "# Baptism\n\nSynthetic content.\n";

        var result = writer.WriteUtf8Text(destination, content);

        Assert.True(result.WasWritten);
        Assert.Equal(Path.GetFullPath(destination), result.DestinationPath);
        Assert.Equal(content, File.ReadAllText(result.DestinationPath));
        Assert.Equal(
            FingerprintHelper.ComputeFullFingerprint(content),
            result.OutputFingerprint);
        Assert.Empty(Directory.EnumerateFiles(
            fixture.OutputRoot,
            "*" + AtomicOutputWriter.TemporaryFileSuffix,
            SearchOption.AllDirectories)
            .Where(AtomicOutputWriter.IsOwnedTemporaryFile));
    }

    [Fact]
    public void AtomicWriterReplacesExistingOutputOnlyAtVerifiedDestination()
    {
        using var fixture = new OutputFixture();
        var destination = Path.Combine(fixture.OutputRoot, "site", "page.md");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.WriteAllText(destination, "old");
        var writer = new AtomicOutputWriter(fixture.PathSafety);

        var result = writer.WriteUtf8Text(destination, "new");

        Assert.Equal("new", File.ReadAllText(destination));
        Assert.Equal(FingerprintHelper.ComputeFullFingerprint("new"), result.OutputFingerprint);
    }

    [Fact]
    public void AtomicWriterRevalidatesDestinationsBeforeWriting()
    {
        using var fixture = new OutputFixture();
        var outside = Path.Combine(fixture.Root, "outside.md");
        var writer = new AtomicOutputWriter(fixture.PathSafety);

        Assert.Throws<PathSafetyException>(() => writer.WriteUtf8Text(outside, "unsafe"));
        Assert.False(File.Exists(outside));
    }

    [Fact]
    public void OwnershipVerifierRejectsProvenanceMismatch()
    {
        using var fixture = new OutputFixture();
        var destination = Path.Combine(fixture.OutputRoot, "site", "page.md");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        var source = new ProvenanceSource
        {
            SourceSite = "different.example",
            SourceHtml = "page.html",
            Title = "Different"
        };
        var fingerprint = FingerprintHelper.ComputeFullFingerprint("owner");
        File.WriteAllText(destination, FrontmatterWriter.GenerateFrontmatter(source, fingerprint) + "owner");

        var result = new OutputOwnershipVerifier(fixture.PathSafety).Verify(
            destination,
            manifestEntry: null,
            expectedSourceSite: "church.example",
            expectedSourceHtml: "page.html",
            expectedRelativeOutputPath: "page.md");

        Assert.False(result.IsSafeToWrite);
        Assert.Equal(OutputOwnershipStatus.ProvenanceMismatch, result.Status);
    }

    [Fact]
    public void OwnershipVerifierRejectsModifiedOutputAgainstManifest()
    {
        using var fixture = new OutputFixture();
        var destination = Path.Combine(fixture.OutputRoot, "church.example", "page.md");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var originalFingerprint = FingerprintHelper.ComputeFullFingerprint("original");
        var source = new ProvenanceSource
        {
            SourceSite = "church.example",
            SourceHtml = "page.html",
            Title = "Page"
        };
        var content = FrontmatterWriter.GenerateFrontmatter(source, originalFingerprint) + "human-edit";
        File.WriteAllText(destination, content);

        var manifestEntry = new PerSiteManifestPageEntry
        {
            SourceSite = "church.example",
            SourceHtml = "page.html",
            SanitizedBaseName = "page",
            FinalFilename = "page",
            RelativeOutputPath = "church.example/page.md",
            OutputFingerprint = originalFingerprint,
            Status = ProcessingStatus.Success
        };

        var result = new OutputOwnershipVerifier(fixture.PathSafety).Verify(
            destination,
            manifestEntry,
            expectedSourceSite: "church.example",
            expectedSourceHtml: "page.html",
            expectedRelativeOutputPath: "church.example/page.md");

        Assert.False(result.IsSafeToWrite);
        Assert.Equal(OutputOwnershipStatus.OutputFingerprintMismatch, result.Status);
    }

    [Fact]
    public void OwnershipVerifierAcceptsMatchedManifestFrontmatterAndFingerprint()
    {
        using var fixture = new OutputFixture();
        var destination = Path.Combine(fixture.OutputRoot, "church.example", "page.md");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var source = new ProvenanceSource
        {
            SourceSite = "church.example",
            SourceHtml = "page.html",
            Title = "Page"
        };
        var actualFingerprint = FingerprintHelper.ComputeFullFingerprint("body");
        var content = FrontmatterWriter.GenerateFrontmatter(source, actualFingerprint) + "body";
        File.WriteAllText(destination, content);

        var manifestEntry = new PerSiteManifestPageEntry
        {
            SourceSite = "church.example",
            SourceHtml = "page.html",
            SanitizedBaseName = "page",
            FinalFilename = "page",
            RelativeOutputPath = "church.example/page.md",
            OutputFingerprint = actualFingerprint,
            Status = ProcessingStatus.Success
        };

        var result = new OutputOwnershipVerifier(fixture.PathSafety).Verify(
            destination,
            manifestEntry,
            "church.example",
            "page.html",
            "church.example/page.md");

        Assert.True(result.IsSafeToWrite, result.Message);
        Assert.Equal(OutputOwnershipStatus.OwnedAndMatched, result.Status);
    }

    [Fact]
    public void OwnershipVerifierRejectsManifestExpectedPathMismatch()
    {
        using var fixture = new OutputFixture();
        var destination = Path.Combine(fixture.OutputRoot, "church.example", "new-name.md");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.WriteAllText(destination, "existing");
        var manifestEntry = new PerSiteManifestPageEntry
        {
            SourceSite = "church.example",
            SourceHtml = "page.html",
            SanitizedBaseName = "page",
            FinalFilename = "page",
            RelativeOutputPath = "church.example/old-name.md",
            Status = ProcessingStatus.Success
        };

        var result = new OutputOwnershipVerifier(fixture.PathSafety).Verify(
            destination,
            manifestEntry,
            "church.example",
            "page.html",
            "church.example/new-name.md");

        Assert.False(result.IsSafeToWrite);
        Assert.Equal(OutputOwnershipStatus.ExpectedPathMismatch, result.Status);
    }

    [Fact]
    public void CleanupRemovesOnlyPositivelyIdentifiedApplicationTemporaryFiles()
    {
        using var fixture = new OutputFixture();
        var ownedTemp = Path.Combine(
            fixture.OutputRoot,
            ".website-markdown-extractor-" + Guid.NewGuid().ToString("N") + ".tmp");
        File.WriteAllText(ownedTemp, "incomplete");
        var arbitraryTemp = Path.Combine(fixture.OutputRoot, "unrelated.tmp");
        File.WriteAllText(arbitraryTemp, "keep");

        var removed = new AtomicOutputWriter(fixture.PathSafety).CleanUpOwnedTemporaryFiles();

        Assert.Contains(ownedTemp, removed);
        Assert.False(File.Exists(ownedTemp));
        Assert.True(File.Exists(arbitraryTemp));
    }

    [Fact]
    public void InterruptedOwnedTempFileIsNeverTreatedAsCompletedOutput()
    {
        using var fixture = new OutputFixture();
        var interruptedTemp = Path.Combine(
            fixture.OutputRoot,
            ".website-markdown-extractor-" + Guid.NewGuid().ToString("N") + ".tmp");
        File.WriteAllText(interruptedTemp, "partial");

        Assert.False(File.Exists(Path.Combine(fixture.OutputRoot, "completed.md")));
        Assert.True(File.Exists(interruptedTemp));

        new AtomicOutputWriter(fixture.PathSafety).CleanUpOwnedTemporaryFiles();

        Assert.False(File.Exists(interruptedTemp));
    }

    [Fact]
    public void FrontmatterMismatchDoesNotAllowReplacement()
    {
        using var fixture = new OutputFixture();
        var destination = Path.Combine(fixture.OutputRoot, "church.example", "page.md");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.WriteAllText(destination, "# no frontmatter\n");

        var result = new OutputOwnershipVerifier(fixture.PathSafety).Verify(
            destination,
            manifestEntry: null,
            "church.example",
            "page.html",
            "church.example/page.md");

        Assert.False(result.IsSafeToWrite);
        Assert.Equal(OutputOwnershipStatus.FrontmatterMismatch, result.Status);
    }

    private sealed class OutputFixture : IDisposable
    {
        public string Root { get; } =
            Path.Combine(Path.GetTempPath(), $"WebsiteMarkdownExtractor.AtomicTests-{Guid.NewGuid():N}");
        public string SourceRoot { get; }
        public string OutputRoot { get; }
        public PathSafetyValidator PathSafety { get; }

        public OutputFixture()
        {
            Directory.CreateDirectory(Root);
            SourceRoot = Directory.CreateDirectory(Path.Combine(Root, "source")).FullName;
            OutputRoot = Directory.CreateDirectory(Path.Combine(Root, "output")).FullName;
            PathSafety = new PathSafetyValidator(SourceRoot, OutputRoot);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
