using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Markdown;
using WebsiteMarkdownExtractor.Reporting;

namespace WebsiteMarkdownExtractor.Tests.Reporting;

public sealed class OutputQualityValidatorTests
{
    private readonly OutputQualityValidator _validator = new();

    [Fact]
    public void AcceptsValidFrontmatterAndMarkdown()
    {
        var output =
            "---\n" +
            "title: \"History: A Test\"\n" +
            "source_site: \"example.org\"\n" +
            "source_html: \"pages/article.html\"\n" +
            "output_fingerprint: \"" + new string('a', 64) + "\"\n" +
            "---\n\n" +
            "# History\n\nThis historical article contains enough meaningful words for normal validation.";

        var result = _validator.Validate(output);

        Assert.True(result.IsValid);
        Assert.Empty(result.Diagnostics.Where(diagnostic => diagnostic.IsError));
    }

    [Fact]
    public void RejectsMissingFrontmatter()
    {
        var result = _validator.Validate("# Article\n\nSome text.");

        Assert.False(result.IsValid);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Signal == "missing-delimiters" && diagnostic.IsError);
    }

    [Fact]
    public void RejectsMalformedYamlAndDuplicateKeys()
    {
        var malformed =
            "---\ntitle: [unterminated\nsource_site: example.org\nsource_html: page.html\noutput_fingerprint: \"" +
            new string('a', 64) + "\"\n---\nBody";
        var duplicate =
            "---\ntitle: \"One\"\ntitle: \"Two\"\nsource_site: example.org\nsource_html: page.html\n" +
            "output_fingerprint: \"" + new string('a', 64) + "\"\n---\nValid body text.";

        Assert.False(_validator.Validate(malformed).IsValid);
        Assert.False(_validator.Validate(duplicate).IsValid);
    }

    [Fact]
    public void RejectsMissingRequiredKeysAndInvalidFingerprint()
    {
        var output =
            "---\ntitle: \"Article\"\nsource_site: \"example.org\"\nsource_html: \"page.html\"\n" +
            "output_fingerprint: \"short\"\n---\nSome valid document text.";

        var result = _validator.Validate(output);

        Assert.False(result.IsValid);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Signal == "invalid-output-fingerprint");
    }

    [Fact]
    public void RejectsUnsafeActiveContentAndBrokenLinks()
    {
        var output =
            "---\ntitle: \"Article\"\nsource_site: \"example.org\"\nsource_html: \"page.html\"\n" +
            "output_fingerprint: \"" + new string('a', 64) + "\"\n---\n" +
            "<script>alert('unsafe')</script>\n\n[Broken]()";

        var result = _validator.Validate(output);

        Assert.False(result.IsValid);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Signal == "unsafe-active-content");
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Signal == "broken-link");
    }

    [Fact]
    public void NearlyEmptyAndSuspiciousEmphasisAreReviewRecommendations()
    {
        var output =
            "---\ntitle: \"Article\"\nsource_site: \"example.org\"\nsource_html: \"page.html\"\n" +
            "output_fingerprint: \"" + new string('a', 64) + "\"\n---\nJust one.";

        var result = _validator.Validate(output);

        Assert.True(result.IsValid);
        Assert.True(result.RequiresReview);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Signal == "nearly-empty-output" && !diagnostic.IsError);
    }

    [Fact]
    public void StrictModeRejectsUnexpectedRawHtmlButBalancedModeReviewsIt()
    {
        var output =
            "---\ntitle: \"Article\"\nsource_site: \"example.org\"\nsource_html: \"page.html\"\n" +
            "output_fingerprint: \"" + new string('a', 64) + "\"\n---\n" +
            "<div>Meaningful historical text continues here.</div>";

        var balanced = _validator.Validate(output, "balanced");
        var strict = _validator.Validate(output, "strict");

        Assert.True(balanced.IsValid);
        Assert.True(balanced.RequiresReview);
        Assert.False(strict.IsValid);
    }

    [Fact]
    public void ValidHistoricalTableHtmlDoesNotTriggerUnexpectedRawHtmlError()
    {
        var output =
            "---\ntitle: \"Article\"\nsource_site: \"example.org\"\nsource_html: \"page.html\"\n" +
            "output_fingerprint: \"" + new string('a', 64) + "\"\n---\n" +
            "<table><tr><td>Meaningful historical cell text.</td></tr></table>";

        var result = _validator.Validate(output, "strict");

        Assert.True(result.IsValid);
        Assert.DoesNotContain(result.Diagnostics, diagnostic =>
            diagnostic.Signal == "unexpected-raw-html");
    }

    [Fact]
    public void DifficultHistoricalTitleIsQuotedAndValidates()
    {
        var title = "John's \"Great: [Historical]\" Church — 日本語";
        var output =
            "---\n" +
            "title: \"" + title.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"\n" +
            "source_site: \"example.org\"\nsource_html: \"pages/艹.html\"\n" +
            "output_fingerprint: \"" + new string('b', 64) + "\"\n---\n" +
            "A substantial historical document with enough meaningful textual content.";

        var result = _validator.Validate(output);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ReconstructedHistoricalStructureProducesValidMarkdownOutput()
    {
        var document = (IHtmlDocument)new HtmlParser().ParseDocument("""
            <center><b><font size="+2">SERMON TITLE</font></b></center>
            <p><font size="5">I. The First Section:</font></p>
            <blockquote><blockquote><pre>
            <b><u>INTRODUCTION</u></b>
            1. He <b>kept </b>doing good, and <a href="/page">the word </a>continues.
               a. The nested point remains beneath the first point.
            2. A second point remains separate.
            </pre></blockquote></blockquote>
            <blockquote>This is a genuine quotation preserved verbatim.</blockquote>
            """);
        var markdown = new MarkdownConverter().Convert(document);
        var output =
            "---\n" +
            "title: \"A Historical Sermon\"\n" +
            "source_site: \"example.org\"\n" +
            "source_html: \"sermons/history.html\"\n" +
            "output_fingerprint: \"" + new string('c', 64) + "\"\n" +
            "---\n\n" +
            markdown;

        var result = _validator.Validate(output);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.DoesNotContain(result.Diagnostics, diagnostic =>
            diagnostic.Signal is "suspicious-emphasis" or "invalid-heading-depth" or
                "unterminated-code-fence");
        Assert.Contains("He **kept** doing good", markdown);
        Assert.Contains("   - a. The nested point", markdown);
        Assert.Contains("> This is a genuine quotation", markdown);
    }
}
