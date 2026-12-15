using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class ErrorPageClassifierTests
{
    private static readonly string LongProse = string.Join(
        " ",
        Enumerable.Repeat(
            "The historical document explains the subject with context, evidence, and careful detail.",
            8));

    private readonly ErrorPageClassifier _classifier = new();

    [Theory]
    [InlineData("404 Not Found", "Page Not Found")]
    [InlineData("403 Forbidden", "Access Denied")]
    [InlineData("500 Server Error", "Internal Server Error")]
    public void RejectsClearHttpErrorPagesWithMultipleSignals(string title, string heading)
    {
        var document = Parse($$"""
            <html>
              <head><title>{{title}}</title></head>
              <body><main class="error-page"><h1>{{heading}}</h1><p>The requested page is unavailable.</p></main></body>
            </html>
            """);

        var result = _classifier.Classify("site/error.html", document, new ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.ErrorPage, result.Kind);
        Assert.Equal(PageConfidenceCategory.Rejected, result.Confidence);
        Assert.False(string.IsNullOrWhiteSpace(result.RejectionReason));
        Assert.Contains(result.Evidence, item => item.Signal == "error-in-title");
        Assert.Contains(result.Evidence, item => item.Signal == "error-in-heading");
        Assert.Contains(result.Evidence, item => item.Signal == "known-error-selector");
        Assert.Equal("site/error.html", result.SourceRelativePath);
    }

    [Fact]
    public void RejectsAnEmptyDocument()
    {
        var result = _classifier.Classify(
            "site/empty.html",
            Parse("<html><head><title></title></head><body></body></html>"),
            new ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.Empty, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "empty-visible-text");
    }

    [Fact]
    public void RejectsAPlaceholderPage()
    {
        var result = _classifier.Classify(
            "site/placeholder.html",
            Parse("<html><head><title>Coming Soon</title></head><body><h1>Under construction</h1><p>Please check back.</p></body></html>"),
            new ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.Placeholder, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "placeholder-text");
    }

    [Fact]
    public void RecognizesContentFreeRefreshRedirectBeforeClassifyingItAsEmpty()
    {
        var result = _classifier.Classify(
            "site/redirect.html",
            Parse("<html><head><meta http-equiv=\"refresh\" content=\"0;url=/new\"><link rel=\"canonical\" href=\"/new\"></head><body></body></html>"),
            new ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.RedirectOnly, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "meta-refresh");
        Assert.Contains(result.Evidence, item => item.Signal == "canonical-metadata");
    }

    [Fact]
    public void RejectsPagesContainingOnlyWebsiteChrome()
    {
        var result = _classifier.Classify(
            "site/chrome.html",
            Parse("<html><body><header><nav><a href=\"/\">Home</a><a href=\"/about\">About</a><a href=\"/contact\">Contact</a></nav></header></body></html>"),
            new ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.ChromeOnly, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "chrome-dominates");
        Assert.Contains(result.Evidence, item => item.Signal == "high-link-density");
    }

    [Fact]
    public void RejectsInterstitialPagesWithoutMeaningfulContent()
    {
        var result = _classifier.Classify(
            "site/interstitial.html",
            Parse("<html><body><main><h1>Security check</h1><p>Verify you are human.</p></main></body></html>"),
            new ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.Interstitial, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "interstitial-text");
    }

    [Fact]
    public void RejectsDownloaderGeneratedFailureNotices()
    {
        var result = _classifier.Classify(
            "site/download-failure.html",
            Parse("<html><body><p>Failed to download the requested page.</p></body></html>"),
            new ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.ErrorPage, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "downloader-failure");
    }

    [Fact]
    public void RoutesBlankFramesToRejectedEmptyClassification()
    {
        var result = _classifier.Classify(
            "site/blank-frame.html",
            Parse("<html><body><iframe src=\"about:blank\"></iframe></body></html>"),
            new ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.Empty, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "frame-element");
    }

    [Fact]
    public void RoutesUncertainErrorLikePagesToReviewWithEvidence()
    {
        var result = _classifier.Classify(
            "site/uncertain.html",
            Parse("<html><head><title>Notice</title></head><body><p>The requested record may be unavailable in this copy.</p></body></html>"),
            new ExtractorConfiguration());

        Assert.True(result.RequiresReview);
        Assert.Equal(PageClassificationKind.Unknown, result.Kind);
        Assert.Equal(PageConfidenceCategory.Low, result.Confidence);
        Assert.Contains(result.Evidence, item => item.Signal == "visible-text-length");
        Assert.Contains(result.Diagnostics, message => message.Contains("routed to review", StringComparison.Ordinal));
        Assert.Equal("site/uncertain.html", result.SourceRelativePath);
    }

    [Fact]
    public void MissingParsedDocumentIsRoutedToReviewRatherThanRejected()
    {
        var result = _classifier.Classify(
            "site/unreadable.html",
            document: null,
            new ExtractorConfiguration(),
            loadingDiagnostics: new[]
            {
                new HtmlDecodingDiagnostic("The HTML file could not be decoded.", IsError: true, RequiresReview: true)
            });

        Assert.True(result.RequiresReview);
        Assert.False(result.IsRejected);
        Assert.Equal(PageClassificationKind.Unknown, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "missing-document");
        Assert.Contains(result.Diagnostics, message => message.Contains("could not be decoded", StringComparison.Ordinal));
    }

    [Fact]
    public void ErrorTerminologyWithoutCorroborationIsNotRejected()
    {
        var result = _classifier.Classify(
            "site/short-error-discussion.html",
            Parse("<html><head><title>A short article about 404 errors</title></head><body><h1>Understanding 404 errors</h1><p>This note explains a 404 response.</p></body></html>"),
            new ExtractorConfiguration());

        Assert.False(result.IsRejected);
        Assert.True(result.RequiresReview);
        Assert.Contains(result.Evidence, item => item.Signal == "error-terminology-in-body");
    }

    [Fact]
    public void DoesNotRejectAnArticleMerelyBecauseItDiscusses404Errors()
    {
        var document = Parse($$"""
            <html>
              <head><title>Understanding 404 Errors</title></head>
              <body>
                <main>
                  <article class="article-content">
                    <h1>Understanding 404 Errors</h1>
                    <p>{{LongProse}} A 404 page not found response is one example discussed here.</p>
                    <p>{{LongProse}}</p>
                  </article>
                </main>
              </body>
            </html>
            """);
        var selection = SelectContent(document, ".article-content");

        var result = _classifier.Classify(
            "site/understanding-404.html",
            document,
            new ExtractorConfiguration(),
            selection);

        Assert.False(result.IsRejected);
        Assert.Equal(PageClassificationKind.Content, result.Kind);
        Assert.Equal(PageDisposition.Continue, result.Disposition);
        Assert.Equal(PageConfidenceCategory.High, result.Confidence);
        Assert.Contains(result.Evidence, item => item.Signal == "error-terminology-in-body");
        Assert.Contains(result.Evidence, item => item.Signal == "candidate-selected");
    }

    [Fact]
    public void ClassifiesSubstantialReadableContentWithoutCandidateEvidenceAsMediumConfidence()
    {
        var document = Parse($$"""
            <html>
              <head><title>History of the local community</title></head>
              <body><p>{{LongProse}}</p><p>{{LongProse}}</p></body>
            </html>
            """);

        var result = _classifier.Classify("site/history.html", document, new ExtractorConfiguration());

        Assert.Equal(PageDisposition.Continue, result.Disposition);
        Assert.Equal(PageConfidenceCategory.Medium, result.Confidence);
    }

    [Fact]
    public void AppliesConfiguredLowConfidenceSkipAndExtractActionsExplicitly()
    {
        var document = Parse("<html><body><p>A short but plausible note about a local event.</p></body></html>");

        var skipResult = _classifier.Classify(
            "site/short.html",
            document,
            new ExtractorConfiguration { Defaults = new ExtractorDefaults { LowConfidenceAction = "skip" } });
        var extractResult = _classifier.Classify(
            "site/short.html",
            document,
            new ExtractorConfiguration { Defaults = new ExtractorDefaults { LowConfidenceAction = "extract" } });

        Assert.Equal(PageDisposition.SkipLowConfidence, skipResult.Disposition);
        Assert.Contains(skipResult.Diagnostics, message => message.Contains("source remains unchanged", StringComparison.Ordinal));
        Assert.Equal(PageDisposition.Continue, extractResult.Disposition);
        Assert.Equal(PageConfidenceCategory.Low, extractResult.Confidence);
        Assert.Contains(extractResult.Diagnostics, message => message.Contains("low-confidence status remains recorded", StringComparison.Ordinal));
    }

    [Fact]
    public void ConfiguredErrorPatternIsCaseInsensitiveAndRequiresWeakContentToReject()
    {
        var configuration = new ExtractorConfiguration
        {
            ErrorPagePatterns = new List<string> { "This page is unavailable" }
        };
        var document = Parse("<html><body><p>THIS PAGE IS UNAVAILABLE</p></body></html>");

        var result = _classifier.Classify("site/unavailable.html", document, configuration);

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.ErrorPage, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "configured-error-pattern");
    }

    [Theory]
    [InlineData("The page cannot be found", "Internet Information Services")]
    [InlineData("The requested URL was not found on this server", "Apache")]
    [InlineData("404 Not Found", "nginx")]
    public void RejectsHistoricalServerGeneratedErrorSignatures(string heading, string serverName)
    {
        var document = Parse($$"""
            <html>
              <head><title>{{serverName}} {{heading}}</title></head>
              <body><h1>{{heading}}</h1><p>{{serverName}} generated this response.</p></body>
            </html>
            """);

        var result = _classifier.Classify("site/server-error.html", document, new ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.ErrorPage, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "known-server-error-signature");
    }

    [Fact]
    public void RejectsMaintenancePagesWithoutSubstantialDocumentContent()
    {
        var document = Parse("""
            <html>
              <head><title>Scheduled Maintenance</title></head>
              <body><main><h1>Temporarily unavailable</h1><p>This site is offline for scheduled maintenance.</p></main></body>
            </html>
            """);

        var result = _classifier.Classify("site/maintenance.html", document, new ExtractorConfiguration());

        Assert.True(result.IsRejected);
        Assert.Equal(PageClassificationKind.Placeholder, result.Kind);
        Assert.Contains(result.Evidence, item => item.Signal == "placeholder-text");
    }

    private static ContentCandidateSelectionResult SelectContent(IDocument document, string? selector = null)
    {
        var configuration = new ExtractorConfiguration { ConfigVersion = 1 };
        var website = new WebsiteConfiguration
        {
            Name = "site",
            Match = new WebsiteMatchConfiguration { SourceDirectories = new List<string> { "site" } }
        };
        if (selector is not null)
        {
            configuration.Profiles["configured"] = new ExtractionProfile
            {
                ContentSelectors = new List<string> { selector }
            };
            website.Profile = "configured";
        }

        configuration.Websites.Add(website);
        var resolution = new PageConfigurationResolver().Resolve(configuration, new PageMatchContext
        {
            WebsiteName = "site",
            SourceDirectory = "site",
            RelativeSourcePath = "page.html",
            Document = document
        });
        return new ContentCandidateScoringService().Select(document, resolution);
    }

    private static IDocument Parse(string html) => new HtmlParser().ParseDocument(html);
}
