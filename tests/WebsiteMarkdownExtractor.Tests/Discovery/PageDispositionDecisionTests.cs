using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class PageDispositionDecisionTests
{
    private readonly PageDispositionDecisionService _decisions = new();
    private readonly ContentCandidateScoringService _scoring = new();
    private readonly ErrorPageClassifier _classifier = new();
    private readonly PageConfigurationResolver _resolver = new();

    [Fact]
    public void HistoricalGenericFallbackWithContentLowIsReady()
    {
        var document = ParseHistoricalProse();
        var resolution = Resolve(document);
        var candidates = _scoring.Select(document, resolution);
        var classification = _classifier.Classify(
            "010500-b.htm",
            document,
            new ExtractorConfiguration { ConfigVersion = 1, Defaults = resolution.Defaults.Value },
            candidates);

        var decision = _decisions.Decide(candidates, classification);

        Assert.True(candidates.SelectedCandidates.Count > 0);
        Assert.Equal(PageConfidenceCategory.Low, classification.Confidence);
        Assert.Equal(PageDispositionDecisionKind.Ready, decision.Kind);
    }

    [Fact]
    public void HistoricalGenericFallbackWithContentMediumIsReady()
    {
        var document = ParseHistoricalMedium();
        var resolution = Resolve(document);
        var candidates = _scoring.Select(document, resolution);
        var classification = _classifier.Classify(
            "031300-a.htm",
            document,
            new ExtractorConfiguration { ConfigVersion = 1, Defaults = resolution.Defaults.Value },
            candidates);

        var decision = _decisions.Decide(candidates, classification);

        Assert.Equal(PageDispositionDecisionKind.Ready, decision.Kind);
        Assert.Contains(candidates.SelectedCandidates, candidate =>
            candidate.Element.TagName is "BODY" or "ARTICLE" or "DIV" or "TABLE" or "TD");
    }

    [Fact]
    public void NavigationOnlyPageIsRejected()
    {
        var document = Parse("""
            <html><body><nav>
              <a href="/one">One</a><a href="/two">Two</a>
              <a href="/three">Three</a><a href="/four">Four</a>
            </nav></body></html>
            """);
        var resolution = Resolve(document);
        var candidates = _scoring.Select(document, resolution);
        var classification = _classifier.Classify(
            "navigation.htm",
            document,
            new ExtractorConfiguration { ConfigVersion = 1, Defaults = resolution.Defaults.Value },
            candidates);

        var decision = _decisions.Decide(candidates, classification);

        Assert.Equal(PageDispositionDecisionKind.Rejected, decision.Kind);
    }

    [Fact]
    public void LoginChatPageRemainsReviewOrRejectedRatherThanReady()
    {
        var document = Parse("""
            <html><body>
              <form>
                <label>Login</label><input name="username"><input name="password" type="password">
                <button>Log in</button>
              </form>
            </body></html>
            """);
        var resolution = Resolve(document);
        var candidates = _scoring.Select(document, resolution);
        var classification = _classifier.Classify(
            "chat.htm",
            document,
            new ExtractorConfiguration { ConfigVersion = 1, Defaults = resolution.Defaults.Value },
            candidates);

        var decision = _decisions.Decide(candidates, classification);

        Assert.NotEqual(PageDispositionDecisionKind.Ready, decision.Kind);
    }

    [Fact]
    public void ShortInsufficientPageRequiresReview()
    {
        var document = Parse("<html><body><p>Short note.</p></body></html>");
        var resolution = Resolve(document);
        var candidates = _scoring.Select(document, resolution);
        var classification = _classifier.Classify(
            "short.htm",
            document,
            new ExtractorConfiguration { ConfigVersion = 1, Defaults = resolution.Defaults.Value },
            candidates);

        var decision = _decisions.Decide(candidates, classification);

        Assert.Equal(PageDispositionDecisionKind.NeedsReview, decision.Kind);
    }

    [Fact]
    public void GenericFallbackProseIsReadyWithoutGlobalConfidenceReduction()
    {
        var document = ParseHistoricalProse();
        var resolution = Resolve(document);
        var candidates = _scoring.Select(document, resolution);
        var classification = _classifier.Classify(
            "generic.htm",
            document,
            new ExtractorConfiguration { ConfigVersion = 1, Defaults = resolution.Defaults.Value },
            candidates);

        var decision = _decisions.Decide(candidates, classification);

        Assert.Equal(ContentCandidateSelectionSource.GenericFallback, candidates.Source);
        Assert.True(candidates.Confidence >= 0.40);
        Assert.Equal(PageDispositionDecisionKind.Ready, decision.Kind);
    }

    private PageConfigurationResolution Resolve(IDocument document)
    {
        var configuration = new ExtractorConfiguration
        {
            ConfigVersion = 1,
            Defaults = new ExtractorDefaults
            {
                MinimumContentCharacters = 200,
                MaximumLinkDensity = 0.60,
                LowConfidenceAction = "review"
            }
        };
        var website = new WebsiteConfiguration
        {
            Name = "church.example",
            Match = new WebsiteMatchConfiguration
            {
                SourceDirectories = new List<string> { "church.example" }
            }
        };
        configuration.Websites.Add(website);
        return _resolver.Resolve(configuration, new PageMatchContext
        {
            WebsiteName = "church.example",
            SourceDirectory = "church.example",
            RelativeSourcePath = "page.htm",
            Document = document
        });
    }

    private static IDocument Parse(string html) =>
        new HtmlParser().ParseDocument(html);

    private static IDocument ParseHistoricalMedium()
    {
        var prose = string.Join(
            " ",
            Enumerable.Repeat(
                "This historical lesson gives detailed context, explains the lesson, and preserves substantial meaningful prose.",
                10));
        return Parse($"""
            <html><body>
              <div id="lesson-content" class="lesson-content">
                <h1>Historical Lesson</h1>
                <p>{prose}</p>
                <p>{prose}</p>
              </div>
            </body></html>
            """);
    }

    private static IDocument ParseHistoricalProse()
    {
        var prose = string.Join(
            " ",
            Enumerable.Repeat(
                "This historical lesson gives detailed context, explains the lesson, and preserves substantial meaningful prose.",
                12));
        return Parse($"""
            <html><body>
              <p align="center"><strong>Historical Lesson</strong></p>
              <p><strong>{prose}</strong></p>
              <p><strong>{prose}</strong></p>
              <p><a href="sermons.htm">Back</a></p>
            </body></html>
            """);
    }
}
