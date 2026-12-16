using System.Security.Cryptography;
using System.Text;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class HtmlDocumentLoaderTests
{
    private readonly HtmlDocumentLoader _loader = new();

    [Fact]
    public async Task UsesByteOrderMarkAheadOfConflictingMetaCharset()
    {
        const string html = "<meta charset=\"windows-1252\"><p>Caf\u00e9</p>";
        var bytes = Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(html))
            .ToArray();

        var result = await LoadAsync(bytes);

        Assert.True(result.IsSuccessful);
        Assert.Equal(HtmlEncodingSource.ByteOrderMark, result.EncodingEvidence?.Source);
        Assert.Equal("utf-8", result.EncodingEvidence?.EncodingName);
        Assert.Contains("Caf\u00e9", result.HtmlText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DetectsLittleAndBigEndianUtf16ByteOrderMarks(bool bigEndian)
    {
        var encoding = new UnicodeEncoding(bigEndian, byteOrderMark: true);
        var bytes = encoding.GetPreamble()
            .Concat(encoding.GetBytes("<p>Unicode \u03a9</p>"))
            .ToArray();

        var result = await LoadAsync(bytes);

        Assert.True(result.IsSuccessful);
        Assert.Equal(HtmlEncodingSource.ByteOrderMark, result.EncodingEvidence?.Source);
        Assert.Contains("Unicode \u03a9", result.HtmlText);
    }

    [Fact]
    public async Task DetectsMetaCharsetAndPreservesLegacyEncodedText()
    {
        const string html = "<meta charset=\"windows-1252\"><p>She said \"Caf\u00e9's\"</p>";

        var result = await LoadAsync(Encoding.Latin1.GetBytes(html));

        Assert.True(result.IsSuccessful);
        Assert.Equal(HtmlEncodingSource.MetaCharset, result.EncodingEvidence?.Source);
        Assert.Equal("windows-1252", result.EncodingEvidence?.EncodingName);
        Assert.Equal("She said \"Caf\u00e9's\"", result.Document?.QuerySelector("p")?.TextContent);
        Assert.Equal(0, result.ReplacementCharacterCount);
    }

    [Fact]
    public async Task DetectsHttpEquivContentTypeCharset()
    {
        const string html =
            "<meta http-equiv=\"Content-Type\" content=\"text/html; charset=windows-1252\"><p>Caf\u00e9</p>";

        var result = await LoadAsync(Encoding.Latin1.GetBytes(html));

        Assert.Equal(HtmlEncodingSource.HttpEquivMeta, result.EncodingEvidence?.Source);
        Assert.Contains("Caf\u00e9", result.HtmlText);
    }

    [Fact]
    public async Task UsesWebsiteFallbackBeforeGlobalFallback()
    {
        const string html = "<p>Caf\u00e9</p>";
        var configuration = CreateConfiguration();
        configuration.EncodingFallbacks.Websites.Add("CHURCH.ORG", "windows-1252");
        configuration.EncodingFallbacks.Global = "utf-8";

        var result = await LoadAsync(Encoding.Latin1.GetBytes(html), configuration);

        Assert.Equal(HtmlEncodingSource.WebsiteFallback, result.EncodingEvidence?.Source);
        Assert.True(result.EncodingEvidence?.UsedFallback);
        Assert.Contains("Caf\u00e9", result.HtmlText);
    }

    [Fact]
    public async Task UsesGlobalFallbackWhenWebsiteFallbackIsNotConfigured()
    {
        const string html = "<p>Caf\u00e9</p>";
        var configuration = CreateConfiguration();
        configuration.EncodingFallbacks.Global = "windows-1252";

        var result = await LoadAsync(Encoding.Latin1.GetBytes(html), configuration);

        Assert.True(
            result.EncodingEvidence?.Source == HtmlEncodingSource.GlobalFallback,
            string.Join(" | ", result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        Assert.True(result.EncodingEvidence?.UsedFallback);
        Assert.Contains("Caf\u00e9", result.HtmlText);
    }

    [Fact]
    public async Task DecodesProvidedSourceBytesWithoutRereadingOrChangingTheFile()
    {
        using var fixture = new LoaderFixture();
        var originalBytes = Encoding.UTF8.GetBytes("<p>different source bytes</p>");
        var providedBytes = Encoding.Latin1.GetBytes(
            "<meta charset=\"windows-1252\"><p>She said \"Caf\u00e9's\"</p>");
        fixture.Write("source/church.org/index.html", originalBytes);
        var discovery = new WebsiteDiscoveryService().Discover(fixture.SourceRoot);
        var safety = new PathSafetyValidator(fixture.SourceRoot, fixture.OutputRoot);
        var inventory = new HtmlFileDiscoveryService().Discover(discovery, safety);
        var website = Assert.Single(inventory.Websites);
        var file = Assert.Single(website.HtmlFiles);

        var result = await _loader.LoadBytesAsync(file, website.Website, providedBytes);

        Assert.Equal("She said \"Caf\u00e9's\"", result.Document?.QuerySelector("p")?.TextContent);
        Assert.Equal(originalBytes, await File.ReadAllBytesAsync(file.AbsolutePath));
    }

    [Fact]
    public async Task ReportsParserDetectedEncodingWhenNoStrongerEvidenceExists()
    {
        const string html = "<html><body><p>Plain UTF-8 text</p></body></html>";

        var result = await LoadAsync(Encoding.UTF8.GetBytes(html));

        Assert.Equal(HtmlEncodingSource.ParserDetected, result.EncodingEvidence?.Source);
        Assert.Equal("utf-8", result.EncodingEvidence?.EncodingName);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public async Task RequiresReviewWhenUnsupportedMetaCharsetLeavesEncodingAmbiguous()
    {
        const string html = "<meta charset=\"unknown-encoding\"><p>Readable text</p>";

        var result = await LoadAsync(Encoding.UTF8.GetBytes(html));

        Assert.True(result.IsSuccessful);
        Assert.True(result.RequiresReview);
        Assert.Equal("unknown-encoding", result.EncodingEvidence?.DeclaredEncoding);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.RequiresReview &&
            diagnostic.Message.Contains("unsupported encoding", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RequiresReviewForEvenOneReplacementCharacter()
    {
        var bytes = Encoding.UTF8.GetBytes("<meta charset=\"utf-8\"><p>")
            .Concat(new byte[] { 0xFF })
            .Concat(Encoding.UTF8.GetBytes("</p>"))
            .ToArray();

        var result = await LoadAsync(bytes);

        Assert.Equal(1, result.ReplacementCharacterCount);
        Assert.True(result.RequiresReview);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.RequiresReview &&
            diagnostic.Message.Contains("replacement character", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CountsReplacementCharactersAndRoutesSubstantialLossForReview()
    {
        var prefix = Encoding.UTF8.GetBytes("<meta charset=\"utf-8\"><p>");
        var suffix = Encoding.UTF8.GetBytes("</p>");
        var bytes = prefix
            .Concat(Enumerable.Repeat((byte)0xFF, 20))
            .Concat(suffix)
            .ToArray();

        var result = await LoadAsync(bytes);

        Assert.Equal(20, result.ReplacementCharacterCount);
        Assert.True(result.RequiresReview);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Message.Contains("20 replacement character", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReportsUnsupportedFallbackInsteadOfSilentlyAcceptingIt()
    {
        var configuration = CreateConfiguration();
        configuration.EncodingFallbacks.Global = "not-a-real-encoding";

        var result = await LoadAsync(Encoding.UTF8.GetBytes("<p>Some text</p>"), configuration);

        Assert.False(result.IsSuccessful);
        Assert.True(result.RequiresReview);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.IsError && diagnostic.Message.Contains("unsupported", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task UsesFallbackAfterAnUnsupportedMetaDeclaration()
    {
        const string html = "<meta charset=\"not-a-real-encoding\"><p>Caf\u00e9</p>";
        var configuration = CreateConfiguration();
        configuration.EncodingFallbacks.Global = "windows-1252";

        var result = await LoadAsync(Encoding.Latin1.GetBytes(html), configuration);

        Assert.True(
            result.EncodingEvidence?.Source == HtmlEncodingSource.GlobalFallback,
            string.Join(" | ", result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        Assert.Contains("Caf\u00e9", result.HtmlText);
        Assert.Equal("not-a-real-encoding", result.EncodingEvidence?.DeclaredEncoding);
        Assert.True(result.RequiresReview);
        Assert.Contains(result.Diagnostics, diagnostic =>
            !diagnostic.IsError && diagnostic.Message.Contains("unsupported encoding", StringComparison.OrdinalIgnoreCase));
    }

    private static ExtractorConfiguration CreateConfiguration() => new()
    {
        ConfigVersion = YamlConfigurationLoader.SupportedConfigVersion
    };

    private async Task<HtmlDocumentLoadResult> LoadAsync(
        byte[] bytes,
        ExtractorConfiguration? configuration = null)
    {
        using var fixture = new LoaderFixture();
        fixture.Write("source/church.org/index.html", bytes);
        var discovery = new WebsiteDiscoveryService().Discover(fixture.SourceRoot);
        var safety = new PathSafetyValidator(fixture.SourceRoot, fixture.OutputRoot);
        var inventory = new HtmlFileDiscoveryService().Discover(discovery, safety);
        var website = Assert.Single(inventory.Websites);
        var file = Assert.Single(website.HtmlFiles);

        var originalHash = SHA256.HashData(bytes);
        var result = await _loader.LoadAsync(file, website.Website, configuration);
        var sourceHash = SHA256.HashData(await File.ReadAllBytesAsync(file.AbsolutePath));
        Assert.Equal(originalHash, sourceHash);
        return result;
    }

    private sealed class LoaderFixture : IDisposable
    {
        public string Root { get; } = Path.Combine(
            Path.GetTempPath(),
            $"WebsiteMarkdownExtractor.HtmlDocumentLoaderTests-{Guid.NewGuid():N}");

        public string SourceRoot { get; }
        public string OutputRoot { get; }

        public LoaderFixture()
        {
            SourceRoot = Directory.CreateDirectory(Path.Combine(Root, "source")).FullName;
            OutputRoot = Directory.CreateDirectory(Path.Combine(Root, "output")).FullName;
        }

        public string Write(string relativePath, byte[] bytes)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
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
