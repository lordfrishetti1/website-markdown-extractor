using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Safety;
using Xunit.Sdk;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class HtmlFileDiscoveryServiceTests
{
    private readonly WebsiteDiscoveryService _websiteDiscovery = new();
    private readonly HtmlFileDiscoveryService _fileDiscovery = new();

    [Fact]
    public void DiscoversNestedHtmlFilesWithCaseInsensitiveExtensionsInStableOrder()
    {
        using var fixture = new DiscoveryFixture();
        fixture.WriteSource("church.org/index.html", "<html></html>");
        fixture.WriteSource("church.org/articles/Deep.HTML", "<html></html>");
        fixture.WriteSource("church.org/legacy/page.HtM", "<html></html>");
        fixture.WriteSource("church.org/readme.txt", "not a page");

        var result = fixture.Discover(_websiteDiscovery, _fileDiscovery);
        var website = Assert.Single(result.Websites);

        Assert.True(result.IsValid);
        Assert.Equal(
            new[]
            {
                "church.org/articles/Deep.HTML",
                "church.org/index.html",
                "church.org/legacy/page.HtM"
            },
            website.HtmlFiles.Select(file => file.SourceRelativePath));
        Assert.All(website.HtmlFiles, file => Assert.True(file.IsReadable));
    }

    [Fact]
    public void KeepsFilesIsolatedByDiscoveredWebsiteBoundary()
    {
        using var fixture = new DiscoveryFixture();
        fixture.WriteSource("church.org/index.html", "<html></html>");
        fixture.WriteSource("church.org/articles/one.html", "<html></html>");
        fixture.WriteSource("example.net/index.htm", "<html></html>");
        fixture.WriteSource("example.net/articles/two.htm", "<html></html>");

        var result = fixture.Discover(_websiteDiscovery, _fileDiscovery);

        Assert.Equal(2, result.Websites.Count);
        var church = Assert.Single(result.Websites.Where(site => site.Website.SourceDirectory == "church.org"));
        var example = Assert.Single(result.Websites.Where(site => site.Website.SourceDirectory == "example.net"));
        Assert.All(church.HtmlFiles, file => Assert.StartsWith("church.org/", file.SourceRelativePath, StringComparison.Ordinal));
        Assert.All(example.HtmlFiles, file => Assert.StartsWith("example.net/", file.SourceRelativePath, StringComparison.Ordinal));
    }

    [Fact]
    public void DoesNotEnumerateTheSeparateOutputRoot()
    {
        using var fixture = new DiscoveryFixture();
        fixture.WriteSource("church.org/index.html", "<html></html>");
        fixture.WriteOutput("church.org/output-page.html", "<html></html>");

        var result = fixture.Discover(_websiteDiscovery, _fileDiscovery);

        var website = Assert.Single(result.Websites);
        Assert.Single(website.HtmlFiles);
        Assert.DoesNotContain(result.Diagnostics, diagnostic =>
            diagnostic.SourceRelativePath?.Contains("output-page", StringComparison.OrdinalIgnoreCase) == true);
    }

    [Fact]
    public void RecordsUnreadableFilesAndContinuesDiscoveringReadablePages()
    {
        using var fixture = new DiscoveryFixture();
        fixture.WriteSource("church.org/index.html", "<html></html>");
        var lockedPath = fixture.WriteSource("church.org/locked.htm", "<html></html>");
        using var lockStream = new FileStream(
            lockedPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.None);

        var result = fixture.Discover(_websiteDiscovery, _fileDiscovery);
        var website = Assert.Single(result.Websites);

        Assert.Single(website.HtmlFiles.Where(file => file.IsReadable));
        var unreadable = Assert.Single(website.HtmlFiles.Where(file => !file.IsReadable));
        Assert.Equal("church.org/locked.htm", unreadable.SourceRelativePath);
        Assert.NotNull(unreadable.FailureReason);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.IsError && diagnostic.SourceRelativePath == unreadable.SourceRelativePath);
    }

    [Fact]
    public void SkipsReparsePointDirectoriesWithoutFollowingTargetsOutsideTheCollection()
    {
        using var fixture = new DiscoveryFixture();
        fixture.WriteSource("church.org/index.html", "<html></html>");
        var externalDirectory = fixture.CreateDirectory("external");
        fixture.Write("external/outside.html", "<html></html>");
        var link = Path.Combine(fixture.SourceRoot, "church.org", "external-link");
        CreateDirectoryLinkOrSkip(link, externalDirectory);

        var result = fixture.Discover(_websiteDiscovery, _fileDiscovery);

        var website = Assert.Single(result.Websites);
        Assert.DoesNotContain(website.HtmlFiles, file =>
            file.SourceRelativePath.Contains("outside.html", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Message.Contains("reparse point", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SkipsSitesWhoseSourceBoundariesOverlap()
    {
        using var fixture = new DiscoveryFixture();
        fixture.WriteSource("batch/page-a.html", "<link rel=\"canonical\" href=\"https://alpha.example/page-a\">");
        fixture.WriteSource("batch/page-b.html", "<link rel=\"canonical\" href=\"https://beta.example/page-b\">");

        var result = fixture.Discover(_websiteDiscovery, _fileDiscovery);

        Assert.Equal(2, result.Websites.Count);
        Assert.All(result.Websites, website => Assert.Empty(website.HtmlFiles));
        Assert.All(result.Websites, website => Assert.True(website.IsWithheld));
        Assert.Empty(result.ProcessableWebsites);
        Assert.All(result.Websites, website => Assert.Equal(2, website.WithheldHtmlFileCount));
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Message.Contains("overlaps another website", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RejectsACollectionThatDoesNotMatchTheValidatedSourceRoot()
    {
        using var fixture = new DiscoveryFixture();
        fixture.WriteSource("church.org/index.html", "<html></html>");
        var collection = _websiteDiscovery.Discover(fixture.SourceRoot);
        var otherSource = fixture.CreateDirectory("other-source");
        var pathSafety = new PathSafetyValidator(otherSource, fixture.OutputRoot);

        Assert.Throws<PathSafetyException>(() => _fileDiscovery.Discover(collection, pathSafety));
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

    private sealed class DiscoveryFixture : IDisposable
    {
        public string Root { get; } = Path.Combine(
            Path.GetTempPath(),
            $"WebsiteMarkdownExtractor.HtmlFileDiscoveryTests-{Guid.NewGuid():N}");

        public string SourceRoot { get; }
        public string OutputRoot { get; }

        public DiscoveryFixture()
        {
            SourceRoot = CreateDirectory("source");
            OutputRoot = CreateDirectory("output");
        }

        public string WriteSource(string relativePath, string content) =>
            Write(Path.Combine("source", relativePath), content);

        public string WriteOutput(string relativePath, string content) =>
            Write(Path.Combine("output", relativePath), content);

        public string Write(string relativePath, string content)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            return path;
        }

        public string CreateDirectory(string relativePath)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(path);
            return path;
        }

        public HtmlFileDiscoveryResult Discover(
            WebsiteDiscoveryService websiteDiscovery,
            HtmlFileDiscoveryService fileDiscovery)
        {
            var collection = websiteDiscovery.Discover(SourceRoot);
            var pathSafety = new PathSafetyValidator(SourceRoot, OutputRoot);
            return fileDiscovery.Discover(collection, pathSafety);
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
