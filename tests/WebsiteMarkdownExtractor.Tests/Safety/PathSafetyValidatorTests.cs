using System.Diagnostics;
using WebsiteMarkdownExtractor.Safety;
using Xunit.Sdk;

namespace WebsiteMarkdownExtractor.Tests.Safety;

public sealed class PathSafetyValidatorTests
{
    [Fact]
    public void RejectsIdenticalRoots()
    {
        using var workspace = new TemporaryWorkspace();
        var root = workspace.CreateDirectory("root");

        Assert.Throws<PathSafetyException>(() => new PathSafetyValidator(root, root));
    }

    [Fact]
    public void RejectsOutputInsideSource()
    {
        using var workspace = new TemporaryWorkspace();
        var source = workspace.CreateDirectory("source");
        var output = Path.Combine(source, "output");

        Assert.Throws<PathSafetyException>(() => new PathSafetyValidator(source, output));
    }

    [Fact]
    public void RejectsSourceInsideOutput()
    {
        using var workspace = new TemporaryWorkspace();
        var output = workspace.CreateDirectory("output");
        var source = workspace.CreateDirectory(Path.Combine("output", "source"));

        Assert.Throws<PathSafetyException>(() => new PathSafetyValidator(source, output));
    }

    [Fact]
    public void CanonicalizesRootsBeforeCheckingOverlap()
    {
        using var workspace = new TemporaryWorkspace();
        var source = workspace.CreateDirectory("source");
        var aliasedOutput = Path.Combine(workspace.Root, "temporary", "..", "source");

        Assert.Throws<PathSafetyException>(() => new PathSafetyValidator(source, aliasedOutput));
    }

    [Fact]
    public void AllowsAnOutputSiblingAndReturnsCanonicalWriteDestination()
    {
        using var workspace = new TemporaryWorkspace();
        var source = workspace.CreateDirectory("source");
        var output = Path.Combine(workspace.Root, "output");
        var validator = new PathSafetyValidator(source, output);
        var destination = Path.Combine(output, "site", "page.md");

        var safeDestination = validator.ValidateWriteDestination(destination);

        Assert.Equal(Path.GetFullPath(destination), safeDestination);
    }

    [Fact]
    public void RejectsWriteDestinationOutsideOutputRoot()
    {
        using var workspace = new TemporaryWorkspace();
        var source = workspace.CreateDirectory("source");
        var output = workspace.CreateDirectory("output");
        var validator = new PathSafetyValidator(source, output);

        Assert.Throws<PathSafetyException>(() =>
            validator.ValidateWriteDestination(Path.Combine(workspace.Root, "other", "page.md")));
    }

    [Fact]
    public void RejectsDestinationContainingParentTraversalEvenWhenItNormalizesInsideOutput()
    {
        using var workspace = new TemporaryWorkspace();
        var source = workspace.CreateDirectory("source");
        var output = workspace.CreateDirectory("output");
        var validator = new PathSafetyValidator(source, output);
        var destination = Path.Combine(output, "temporary", "..", "page.md");

        Assert.Throws<PathSafetyException>(() => validator.ValidateWriteDestination(destination));
    }

    [Fact]
    public void RejectsAWriteToTheOutputRootItself()
    {
        using var workspace = new TemporaryWorkspace();
        var source = workspace.CreateDirectory("source");
        var output = workspace.CreateDirectory("output");
        var validator = new PathSafetyValidator(source, output);

        Assert.Throws<PathSafetyException>(() => validator.ValidateWriteDestination(output));
    }

    [Fact]
    public void RejectsWritingThroughALinkIntoSourceAndLeavesSourceUnchanged()
    {
        using var workspace = new TemporaryWorkspace();
        var source = workspace.CreateDirectory("source");
        var output = workspace.CreateDirectory("output");
        var sourceFile = Path.Combine(source, "archive.html");
        File.WriteAllText(sourceFile, "<html>archival content</html>");
        var originalBytes = File.ReadAllBytes(sourceFile);
        var link = Path.Combine(output, "source-link");
        CreateDirectoryLinkOrSkip(link, source);
        var validator = new PathSafetyValidator(source, output);

        Assert.Throws<PathSafetyException>(() =>
            validator.ValidateWriteDestination(Path.Combine(link, "converted.md")));
        Assert.Equal(originalBytes, File.ReadAllBytes(sourceFile));
    }

    [Fact]
    public void RejectsWritingThroughAJunctionIntoSource()
    {
        using var workspace = new TemporaryWorkspace();
        var source = workspace.CreateDirectory("source");
        var output = workspace.CreateDirectory("output");
        var junction = Path.Combine(output, "source-junction");
        CreateDirectoryJunctionOrSkip(junction, source);

        try
        {
            var validator = new PathSafetyValidator(source, output);
            Assert.Throws<PathSafetyException>(() =>
                validator.ValidateWriteDestination(Path.Combine(junction, "converted.md")));
        }
        finally
        {
            Directory.Delete(junction);
        }
    }

    [Fact]
    public void RejectsAnOutputRootThatResolvesIntoSource()
    {
        using var workspace = new TemporaryWorkspace();
        var source = workspace.CreateDirectory("source");
        var outputLink = Path.Combine(workspace.Root, "output-link");
        CreateDirectoryLinkOrSkip(outputLink, source);

        Assert.Throws<PathSafetyException>(() => new PathSafetyValidator(source, outputLink));
    }

    [Fact]
    public void RejectsMissingSourceAndFileOutputRoots()
    {
        using var workspace = new TemporaryWorkspace();
        var missingSource = Path.Combine(workspace.Root, "missing");
        var output = Path.Combine(workspace.Root, "output");
        Assert.Throws<PathSafetyException>(() => new PathSafetyValidator(missingSource, output));

        var source = workspace.CreateDirectory("source");
        var outputFile = Path.Combine(workspace.Root, "output-file");
        File.WriteAllText(outputFile, "not a directory");
        Assert.Throws<PathSafetyException>(() => new PathSafetyValidator(source, outputFile));
    }

    private static void CreateDirectoryLinkOrSkip(string linkPath, string targetPath)
    {
        try
        {
            Directory.CreateSymbolicLink(linkPath, targetPath);
        }
        catch (Exception exception) when (
            exception is UnauthorizedAccessException or PlatformNotSupportedException or IOException)
        {
            throw SkipException.ForSkip($"Directory symlinks are unavailable in this environment: {exception.Message}");
        }
    }

    private static void CreateDirectoryJunctionOrSkip(string junctionPath, string targetPath)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw SkipException.ForSkip("Directory junctions are Windows-specific.");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("/d");
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("mklink");
        startInfo.ArgumentList.Add("/J");
        startInfo.ArgumentList.Add(junctionPath);
        startInfo.ArgumentList.Add(targetPath);

        using var process = Process.Start(startInfo);
        if (process is null)
        {
            throw SkipException.ForSkip("Could not start cmd.exe to create a directory junction.");
        }

        var standardOutput = process.StandardOutput.ReadToEnd();
        var standardError = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw SkipException.ForSkip(
                $"Directory junctions are unavailable in this environment: {standardOutput} {standardError}");
        }
    }

    private sealed class TemporaryWorkspace : IDisposable
    {
        public string Root { get; } =
            Path.Combine(Path.GetTempPath(), $"WebsiteMarkdownExtractor.Tests-{Guid.NewGuid():N}");

        public TemporaryWorkspace() => Directory.CreateDirectory(Root);

        public string CreateDirectory(string relativePath)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(path);
            return path;
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }
}
