using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Markdown;

namespace WebsiteMarkdownExtractor.Tests.Markdown;

public sealed class AssetReferenceResolverTests
{
    [Fact]
    public void Resolve_PreservesMeaningfulAndAmbiguousSmallImages()
    {
        var root = Path.Combine(Path.GetTempPath(), "WME-AssetEvidence-" + Guid.NewGuid().ToString("N"));
        var pageDirectory = Directory.CreateDirectory(Path.Combine(root, "pages")).FullName;
        var assetDirectory = Directory.CreateDirectory(Path.Combine(root, "assets")).FullName;
        File.WriteAllBytes(Path.Combine(assetDirectory, "map.png"), new byte[] { 1 });
        File.WriteAllBytes(Path.Combine(assetDirectory, "tiny.png"), new byte[] { 2 });
        File.WriteAllBytes(Path.Combine(assetDirectory, "spacer2.gif"), new byte[] { 3 });

        try
        {
            var document = Parse("""
                <figure>
                  <img src="../assets/map.png" width="10" height="10">
                  <figcaption>Historic map of the region.</figcaption>
                </figure>
                <img src="../assets/tiny.png" width="10" height="10">
                <img src="../assets/spacer2.gif" width="10" height="10">
                """);

            var evidence = new AssetReferenceResolver().Resolve(
                document,
                new AssetResolutionContext
                {
                    SourceRoot = root,
                    SourceHtmlPath = Path.Combine(pageDirectory, "article.html")
                });

            var map = Assert.Single(evidence, item => item.OriginalReference == "../assets/map.png");
            Assert.Equal(AssetReferenceStatus.LocalFound, map.Status);
            Assert.Equal("Historic map of the region.", map.Caption);
            Assert.NotEqual(AssetReferenceStatus.Decorative, map.Status);

            var ambiguous = Assert.Single(evidence, item => item.OriginalReference == "../assets/tiny.png");
            Assert.Equal(AssetReferenceStatus.LocalFound, ambiguous.Status);

            var spacer = Assert.Single(evidence, item => item.OriginalReference == "../assets/spacer2.gif");
            Assert.Equal(AssetReferenceStatus.Decorative, spacer.Status);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Resolve_ReportsNavigationLinksWithoutMisclassifyingContentLinks()
    {
        var root = Path.Combine(Path.GetTempPath(), "WME-AssetLinks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllBytes(Path.Combine(root, "home.gif"), new byte[] { 1 });
        File.WriteAllBytes(Path.Combine(root, "map.jpg"), new byte[] { 2 });

        try
        {
            var document = Parse("""
                <div>
                  <a href="index7.htm"><img src="home.gif" alt="Back"></a>
                  <a href="full-map.html"><img src="map.jpg" alt="Historic map"></a>
                </div>
                """);

            var evidence = new AssetReferenceResolver().Resolve(
                document,
                new AssetResolutionContext
                {
                    SourceRoot = root,
                    SourceHtmlPath = Path.Combine(root, "article.html")
                });

            var navigation = Assert.Single(evidence, item => item.OriginalReference == "home.gif");
            Assert.Equal("index7.htm", navigation.LinkTarget);
            Assert.True(navigation.IsNavigationLinked);

            var content = Assert.Single(evidence, item => item.OriginalReference == "map.jpg");
            Assert.Equal("Historic map", content.AltText);
            Assert.Equal("full-map.html", content.LinkTarget);
            Assert.False(content.IsNavigationLinked);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Resolve_IdentifiesRolloverImageGroupsInHistoricalNavigationTables()
    {
        var root = Path.Combine(Path.GetTempPath(), "WME-AssetRollover-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        foreach (var name in new[]
                 {
                     "one.gif", "two.gif", "three.gif", "map.jpg",
                     "gallery-one.gif", "gallery-two.gif", "gallery-three.gif",
                     "single-photo.gif"
                 })
        {
            File.WriteAllBytes(Path.Combine(root, name), new byte[] { 1 });
        }

        try
        {
            var document = Parse("""
                <table>
                  <tr>
                    <td><a href="one.html" onmouseover="window.status='One';" onmouseout="window.status='';"><img src="one.gif" alt="One"></a></td>
                    <td><a href="two.html" onmouseover="window.status='Two';" onmouseout="window.status='';"><img src="two.gif" alt="Two"></a></td>
                    <td><a href="three.html" onmouseover="window.status='Three';" onmouseout="window.status='';"><img src="three.gif" alt="Three"></a></td>
                  </tr>
                </table>
                <table>
                  <tr>
                    <td><a href="gallery-one.html"><img src="gallery-one.gif" alt="First photograph"></a></td>
                    <td><a href="gallery-two.html"><img src="gallery-two.gif" alt="Second photograph"></a></td>
                    <td><a href="gallery-three.html"><img src="gallery-three.gif" alt="Third photograph"></a></td>
                  </tr>
                </table>
                <table>
                  <tr><td><a href="single-photo.html" onmouseover="window.status='Photograph';" onmouseout="window.status='';"><img src="single-photo.gif" alt="Historical photograph"></a></td></tr>
                </table>
                <figure><a href="full-map.html"><img src="map.jpg" alt="Historic map"></a></figure>
                """);

            var evidence = new AssetReferenceResolver().Resolve(
                document,
                new AssetResolutionContext
                {
                    SourceRoot = root,
                    SourceHtmlPath = Path.Combine(root, "article.html")
                });

            foreach (var name in new[] { "one.gif", "two.gif", "three.gif" })
            {
                var navigation = Assert.Single(evidence, item => item.OriginalReference == name);
                Assert.True(navigation.IsNavigationLinked);
                Assert.Contains("rollover status behavior", navigation.NavigationEvidence);
            }

            var content = Assert.Single(evidence, item => item.OriginalReference == "map.jpg");
            Assert.False(content.IsNavigationLinked);
            Assert.Equal("Historic map", content.AltText);

            Assert.All(
                evidence.Where(item => item.OriginalReference.StartsWith("gallery-", StringComparison.Ordinal)),
                item => Assert.False(item.IsNavigationLinked));
            var singleRollover = Assert.Single(
                evidence,
                item => item.OriginalReference == "single-photo.gif");
            Assert.False(singleRollover.IsNavigationLinked);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Resolve_ReportsRemoteUnsafeAndMissingReferencesWithoutWritingFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), "WME-AssetSafety-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            var filesBefore = Directory.GetFileSystemEntries(root);
            var document = Parse("""
                <img src="https://example.invalid/image.jpg" alt="Remote image">
                <img src="javascript:alert(1)" alt="Unsafe image">
                <img src="missing.png" alt="Missing map">
                <img src="../../outside.png" alt="Escaping image">
                <img src="bad%00.png" alt="Malformed path">
                """);

            var evidence = new AssetReferenceResolver().Resolve(
                document,
                new AssetResolutionContext
                {
                    SourceRoot = root,
                    SourceHtmlPath = Path.Combine(root, "article.html")
                });

            Assert.Contains(evidence, item => item.Status == AssetReferenceStatus.RemoteReference);
            Assert.Contains(evidence, item => item.Status == AssetReferenceStatus.Unsafe);
            Assert.Contains(evidence, item =>
                item.Status == AssetReferenceStatus.LocalMissing &&
                item.OriginalReference == "missing.png");
            Assert.Equal(2, evidence.Count(item => item.Status == AssetReferenceStatus.Malformed));
            Assert.Equal(filesBefore, Directory.GetFileSystemEntries(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static IHtmlDocument Parse(string html) =>
        (IHtmlDocument)new HtmlParser().ParseDocument(html);
}
