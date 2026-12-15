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
}
