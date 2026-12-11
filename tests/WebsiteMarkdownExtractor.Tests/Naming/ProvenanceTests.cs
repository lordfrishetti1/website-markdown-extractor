using System;
using Xunit;
using WebsiteMarkdownExtractor.Naming;

namespace WebsiteMarkdownExtractor.Tests.Naming;

public class FingerprintHelperTests
{
    [Fact]
    public void ComputeShortFingerprint_ReturnsEightCharHex()
    {
        var data = System.Text.Encoding.UTF8.GetBytes("test content");
        var fingerprint = FingerprintHelper.ComputeShortFingerprint(data);

        Assert.NotNull(fingerprint);
        Assert.Equal(8, fingerprint.Length);
        // Should be valid hex
        Assert.True(System.Text.RegularExpressions.Regex.IsMatch(fingerprint, "^[0-9A-F]{8}$"));
    }

    [Fact]
    public void ComputeShortFingerprint_SameInputProducesSameFingerprintDeterministic()
    {
        var data1 = System.Text.Encoding.UTF8.GetBytes("test content");
        var data2 = System.Text.Encoding.UTF8.GetBytes("test content");

        var fp1 = FingerprintHelper.ComputeShortFingerprint(data1);
        var fp2 = FingerprintHelper.ComputeShortFingerprint(data2);

        Assert.Equal(fp1, fp2);
    }

    [Fact]
    public void ComputeShortFingerprint_DifferentInputProduceDifferentFingerprints()
    {
        var data1 = System.Text.Encoding.UTF8.GetBytes("test content 1");
        var data2 = System.Text.Encoding.UTF8.GetBytes("test content 2");

        var fp1 = FingerprintHelper.ComputeShortFingerprint(data1);
        var fp2 = FingerprintHelper.ComputeShortFingerprint(data2);

        Assert.NotEqual(fp1, fp2);
    }

    [Fact]
    public void ComputeFullFingerprint_ReturnsFullSHA256Hex()
    {
        var data = System.Text.Encoding.UTF8.GetBytes("test content");
        var fingerprint = FingerprintHelper.ComputeFullFingerprint(data);

        Assert.NotNull(fingerprint);
        Assert.Equal(64, fingerprint.Length);
        Assert.True(System.Text.RegularExpressions.Regex.IsMatch(fingerprint, "^[0-9A-F]{64}$"));
    }

    [Fact]
    public void ComputeFullFingerprint_ByteArray_SameInputProducesSameFingerprintDeterministic()
    {
        var data1 = System.Text.Encoding.UTF8.GetBytes("test content");
        var data2 = System.Text.Encoding.UTF8.GetBytes("test content");

        var fp1 = FingerprintHelper.ComputeFullFingerprint(data1);
        var fp2 = FingerprintHelper.ComputeFullFingerprint(data2);

        Assert.Equal(fp1, fp2);
    }

    [Fact]
    public void ComputeFullFingerprint_String_SameInputProducesSameFingerprintDeterministic()
    {
        var fp1 = FingerprintHelper.ComputeFullFingerprint("test content");
        var fp2 = FingerprintHelper.ComputeFullFingerprint("test content");

        Assert.Equal(fp1, fp2);
    }

    [Fact]
    public void ComputeFullFingerprint_String_DifferentInputProduceDifferentFingerprints()
    {
        var fp1 = FingerprintHelper.ComputeFullFingerprint("test content 1");
        var fp2 = FingerprintHelper.ComputeFullFingerprint("test content 2");

        Assert.NotEqual(fp1, fp2);
    }

    [Fact]
    public void ComputeFullFingerprint_EmptyString_ProducesConsistentFingerprint()
    {
        var fp1 = FingerprintHelper.ComputeFullFingerprint("");
        var fp2 = FingerprintHelper.ComputeFullFingerprint("");

        Assert.Equal(fp1, fp2);
        Assert.Equal(64, fp1.Length);
    }

    [Fact]
    public void ComputeFullFingerprint_NullByteArray_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => FingerprintHelper.ComputeFullFingerprint((byte[])null!));
    }

    [Fact]
    public void ComputeFullFingerprint_NullString_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => FingerprintHelper.ComputeFullFingerprint((string)null!));
    }

    [Fact]
    public void ComputeShortFingerprint_NullByteArray_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => FingerprintHelper.ComputeShortFingerprint(null!));
    }
}

public class FrontmatterWriterTests
{
    [Fact]
    public void NormalizeSourceHtmlPath_ReplaceBackslashesWithForwardSlashes()
    {
        var path = "articles\\blog\\index.html";
        var normalized = FrontmatterWriter.NormalizeSourceHtmlPath(path);

        Assert.Equal("articles/blog/index.html", normalized);
    }

    [Fact]
    public void NormalizeSourceHtmlPath_RemoveLeadingSlash()
    {
        var path = "/articles/blog/index.html";
        var normalized = FrontmatterWriter.NormalizeSourceHtmlPath(path);

        Assert.Equal("articles/blog/index.html", normalized);
    }

    [Fact]
    public void NormalizeSourceHtmlPath_MixedBackslashesAndLeadingSlash()
    {
        var path = "/articles\\blog\\index.html";
        var normalized = FrontmatterWriter.NormalizeSourceHtmlPath(path);

        Assert.Equal("articles/blog/index.html", normalized);
    }

    [Fact]
    public void NormalizeSourceHtmlPath_EmptyString_ReturnsEmpty()
    {
        var normalized = FrontmatterWriter.NormalizeSourceHtmlPath("");
        Assert.Equal("", normalized);
    }

    [Fact]
    public void NormalizeSourceHtmlPath_NullString_ReturnsEmpty()
    {
        var normalized = FrontmatterWriter.NormalizeSourceHtmlPath(null);
        Assert.Equal("", normalized);
    }

    [Fact]
    public void QuoteYamlString_SimpleString_QuotesIt()
    {
        var result = FrontmatterWriter.QuoteYamlString("simple");
        Assert.Equal("\"simple\"", result);
    }

    [Fact]
    public void QuoteYamlString_EmptyString_ReturnsEmptyQuotedString()
    {
        var result = FrontmatterWriter.QuoteYamlString("");
        Assert.Equal("\"\"", result);
    }

    [Fact]
    public void QuoteYamlString_StringWithDoubleQuote_EscapesQuote()
    {
        var result = FrontmatterWriter.QuoteYamlString("Say \"hello\"");
        Assert.Equal("\"Say \\\"hello\\\"\"", result);
    }

    [Fact]
    public void QuoteYamlString_StringWithBackslash_EscapesBackslash()
    {
        var result = FrontmatterWriter.QuoteYamlString("path\\to\\file");
        Assert.Equal("\"path\\\\to\\\\file\"", result);
    }

    [Fact]
    public void QuoteYamlString_StringWithNewline_EscapesNewline()
    {
        var result = FrontmatterWriter.QuoteYamlString("line1\nline2");
        Assert.Equal("\"line1\\nline2\"", result);
    }

    [Fact]
    public void QuoteYamlString_StringWithColon_QuotesIt()
    {
        var result = FrontmatterWriter.QuoteYamlString("key: value");
        Assert.True(result.StartsWith("\"") && result.EndsWith("\""));
    }

    [Fact]
    public void QuoteYamlString_StringWithLeadingSpace_QuotesIt()
    {
        var result = FrontmatterWriter.QuoteYamlString(" leading space");
        Assert.Equal("\" leading space\"", result);
    }

    [Fact]
    public void QuoteYamlString_StringWithTrailingSpace_QuotesIt()
    {
        var result = FrontmatterWriter.QuoteYamlString("trailing space ");
        Assert.Equal("\"trailing space \"", result);
    }

    [Fact]
    public void GenerateFrontmatter_MinimalRequired_IncludesRequiredFields()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = "My Article"
        };
        var fingerprint = "1234567890abcdef";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        Assert.Contains("---", frontmatter);
        Assert.Contains("title: \"My Article\"", frontmatter);
        Assert.Contains("source_site: \"example.com\"", frontmatter);
        Assert.Contains("source_html: \"articles/index.html\"", frontmatter);
        Assert.Contains("output_fingerprint: \"1234567890abcdef\"", frontmatter);
        Assert.True(frontmatter.Count(c => c == '-') >= 6, "Should have at least 3 --- delimiters (opening, closing)");
    }

    [Fact]
    public void GenerateFrontmatter_WithOptionalFields_IncludesAll()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = "My Article",
            Author = "John Doe",
            Date = "2024-01-01",
            OriginalUrl = "https://example.com/articles/",
            ContentSelector = "#main-content",
            TemplateId = "blog-post-template",
            ExtractionConfidence = 0.95
        };
        var fingerprint = "1234567890abcdef";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        Assert.Contains("author: \"John Doe\"", frontmatter);
        Assert.Contains("date: \"2024-01-01\"", frontmatter);
        Assert.Contains("original_url: \"https://example.com/articles/\"", frontmatter);
        Assert.Contains("content_selector: \"#main-content\"", frontmatter);
        Assert.Contains("template_id: \"blog-post-template\"", frontmatter);
        Assert.Contains("extraction_confidence: 0.9500", frontmatter);
    }

    [Fact]
    public void GenerateFrontmatter_WithNullOptionalFields_OmitsThem()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = "My Article",
            Author = null,
            Date = null
        };
        var fingerprint = "1234567890abcdef";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        Assert.DoesNotContain("author:", frontmatter);
        Assert.DoesNotContain("date:", frontmatter);
    }

    [Fact]
    public void GenerateFrontmatter_WithEmptyOptionalFields_OmitsThem()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = "My Article",
            Author = "",
            Date = ""
        };
        var fingerprint = "1234567890abcdef";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        Assert.DoesNotContain("author:", frontmatter);
        Assert.DoesNotContain("date:", frontmatter);
    }

    [Fact]
    public void GenerateFrontmatter_NormalizeSourceHtmlPath_UsesForwardSlashes()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles\\blog\\index.html",
            Title = "My Article"
        };
        var fingerprint = "1234567890abcdef";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        Assert.Contains("source_html: \"articles/blog/index.html\"", frontmatter);
        Assert.DoesNotContain("source_html: \"articles\\\\blog\\\\index.html\"", frontmatter);
    }

    [Fact]
    public void GenerateFrontmatter_MissingSourceSite_ThrowsArgumentException()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "",
            SourceHtml = "articles/index.html",
            Title = "My Article"
        };

        var ex = Assert.Throws<ArgumentException>(() => 
            FrontmatterWriter.GenerateFrontmatter(source, "fingerprint"));
        Assert.Contains("SourceSite", ex.Message);
    }

    [Fact]
    public void GenerateFrontmatter_MissingSourceHtml_ThrowsArgumentException()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "",
            Title = "My Article"
        };

        var ex = Assert.Throws<ArgumentException>(() => 
            FrontmatterWriter.GenerateFrontmatter(source, "fingerprint"));
        Assert.Contains("SourceHtml", ex.Message);
    }

    [Fact]
    public void GenerateFrontmatter_MissingTitle_ThrowsArgumentException()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = ""
        };

        var ex = Assert.Throws<ArgumentException>(() => 
            FrontmatterWriter.GenerateFrontmatter(source, "fingerprint"));
        Assert.Contains("Title", ex.Message);
    }

    [Fact]
    public void GenerateFrontmatter_MissingFingerprint_ThrowsArgumentException()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = "My Article"
        };

        var ex = Assert.Throws<ArgumentException>(() => 
            FrontmatterWriter.GenerateFrontmatter(source, ""));
        Assert.Contains("OutputFingerprint", ex.Message);
    }

    [Fact]
    public void GenerateFrontmatter_NullSource_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => 
            FrontmatterWriter.GenerateFrontmatter(null!, "fingerprint"));
        Assert.Equal("source", ex.ParamName);
    }

    [Fact]
    public void GenerateFrontmatter_IsValidYaml_StartsAndEndsWithDelimiter()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = "My Article"
        };
        var fingerprint = "1234567890abcdef";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        var lines = frontmatter.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("---", lines[0]);
        Assert.Equal("---", lines[^1]);
    }

    [Fact]
    public void GenerateFrontmatter_SpecialCharactersInTitle_EscapedProperly()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = "Article: \"The Best\" & Beyond"
        };
        var fingerprint = "1234567890abcdef";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        Assert.Contains("title: ", frontmatter);
        // Should be properly quoted and escaped
        Assert.Contains("\\\"", frontmatter);
        Assert.Contains("&", frontmatter); // & is allowed inside quotes
    }

    [Fact]
    public void GenerateFrontmatter_ExtractionConfidenceOutOfRange_Omitted()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = "My Article",
            ExtractionConfidence = 1.5 // Invalid
        };
        var fingerprint = "1234567890abcdef";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        Assert.DoesNotContain("extraction_confidence:", frontmatter);
    }

    [Fact]
    public void GenerateFrontmatter_ExtractionConfidenceZero_Included()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = "My Article",
            ExtractionConfidence = 0.0
        };
        var fingerprint = "1234567890abcdef";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        Assert.Contains("extraction_confidence: 0.0000", frontmatter);
    }

    [Fact]
    public void GenerateFrontmatter_ExtractionConfidenceOne_Included()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "example.com",
            SourceHtml = "articles/index.html",
            Title = "My Article",
            ExtractionConfidence = 1.0
        };
        var fingerprint = "1234567890abcdef";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        Assert.Contains("extraction_confidence: 1.0000", frontmatter);
    }

    [Fact]
    public void GenerateFrontmatter_RealWorldBlogPost_ValidOutput()
    {
        var source = new ProvenanceSource
        {
            SourceSite = "church.org",
            SourceHtml = "history/restoration/index.html",
            Title = "The Restoration Movement",
            Author = "David J. Cole",
            Date = "2024-01-15",
            OriginalUrl = "https://church.org/history/restoration/",
            ExtractionConfidence = 0.98
        };
        var fingerprint = "a1b2c3d4e5f6";

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(source, fingerprint);

        // Verify all required fields
        Assert.Contains("title: \"The Restoration Movement\"", frontmatter);
        Assert.Contains("source_site: \"church.org\"", frontmatter);
        Assert.Contains("source_html: \"history/restoration/index.html\"", frontmatter);
        Assert.Contains("output_fingerprint: \"a1b2c3d4e5f6\"", frontmatter);
        Assert.Contains("author: \"David J. Cole\"", frontmatter);
        Assert.Contains("date: \"2024-01-15\"", frontmatter);
        Assert.Contains("original_url: \"https://church.org/history/restoration/\"", frontmatter);
        Assert.Contains("extraction_confidence: 0.9800", frontmatter);
    }
}
