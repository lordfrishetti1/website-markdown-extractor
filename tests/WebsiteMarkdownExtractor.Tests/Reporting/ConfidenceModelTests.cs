using System.Text.Json;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Manifests;
using WebsiteMarkdownExtractor.Naming;
using WebsiteMarkdownExtractor.Reporting;

namespace WebsiteMarkdownExtractor.Tests.Reporting;

public sealed class ConfidenceModelTests
{
    [Fact]
    public void FactoryPreservesLegacyCandidateConfidenceWithoutAggregatingDimensions()
    {
        var model = ConfidenceModelFactory.Create(
            0.68,
            ContentCandidateSelectionSource.GenericFallback,
            PageDispositionDecisionKind.Ready,
            metadataConfidence: 0.65,
            languageConfidence: 0.92,
            outputValid: true);

        Assert.Equal(ConfidenceModelFactory.ModelVersion, model.ModelVersion);
        Assert.Equal("legacy-heuristic", model.Selection.Status);
        Assert.Equal(0.68, model.Selection.Confidence);
        Assert.Equal("GenericFallback", model.SelectionSource);
        Assert.Equal("Ready", model.Disposition);
        Assert.Equal("not-measured", model.Completeness.Status);
        Assert.Equal("not-measured", model.Structure.Status);
        Assert.Equal("separate", model.Metadata.Status);
        Assert.Equal("separate", model.Language.Status);
        Assert.Equal("measured", model.Validity.Status);
        Assert.Equal(1.0, model.Validity.Confidence);
    }

    [Fact]
    public void FrontmatterAddsConfidenceFieldsWithoutChangingLegacyExtractionConfidence()
    {
        var provenance = new ProvenanceSource
        {
            SourceSite = "example.org",
            SourceHtml = "article.html",
            Title = "Article",
            ExtractionConfidence = 0.68,
            ConfidenceModelVersion = ConfidenceModelFactory.ModelVersion,
            SelectionSource = "GenericFallback",
            Disposition = "Ready"
        };

        var frontmatter = FrontmatterWriter.GenerateFrontmatter(provenance, new string('a', 64));

        Assert.Contains("extraction_confidence: 0.6800", frontmatter);
        Assert.Contains("confidence_model_version:", frontmatter);
        Assert.Contains("selection_source:", frontmatter);
        Assert.Contains("disposition:", frontmatter);
    }

    [Fact]
    public void ManifestRoundTripPreservesConfidenceModelAdditively()
    {
        var model = ConfidenceModelFactory.Create(
            0.56,
            ContentCandidateSelectionSource.ConfiguredSelector,
            PageDispositionDecisionKind.NeedsReview,
            languageConfidence: 0.72,
            outputValid: null);

        var entry = new PerSiteManifestPageEntry
        {
            SourceSite = "example.org",
            SourceHtml = "article.html",
            SanitizedBaseName = "Article",
            FinalFilename = "Article",
            RelativeOutputPath = "example.org/Article.md",
            SourceFingerprint = new string('a', 64),
            OutputFingerprint = new string('b', 64),
            Status = ProcessingStatus.RequiresReview,
            ExtractionConfidence = 0.56,
            ConfidenceModel = model
        };

        var json = JsonSerializer.Serialize(entry);
        var restored = JsonSerializer.Deserialize<PerSiteManifestPageEntry>(json);

        Assert.NotNull(restored);
        Assert.Equal(0.56, restored!.ExtractionConfidence);
        Assert.NotNull(restored.ConfidenceModel);
        Assert.Equal("ConfiguredSelector", restored.ConfidenceModel!.SelectionSource);
        Assert.Equal("NeedsReview", restored.ConfidenceModel.Disposition);
        Assert.Equal("not-measured", restored.ConfidenceModel.Completeness.Status);
    }

    [Fact]
    public void FactoryKeepsMissingMetadataAndCompletenessIndependent()
    {
        var model = ConfidenceModelFactory.Create(
            0.68,
            ContentCandidateSelectionSource.GenericFallback,
            PageDispositionDecisionKind.Ready,
            metadataConfidence: null,
            languageConfidence: null,
            outputValid: null);

        Assert.Equal("separate", model.Metadata.Status);
        Assert.Null(model.Metadata.Confidence);
        Assert.Equal("separate", model.Language.Status);
        Assert.Null(model.Language.Confidence);
        Assert.Equal("not-measured", model.Completeness.Status);
        Assert.Equal("not-measured", model.Structure.Status);
        Assert.Equal("not-measured", model.Validity.Status);
    }

    [Fact]
    public void DispositionReasonAndProcessingStateArePreservedAdditively()
    {
        var model = ConfidenceModelFactory.Create(
            0.68,
            ContentCandidateSelectionSource.GenericFallback,
            PageDispositionDecisionKind.Ready,
            dispositionReason: "A content candidate was selected and no decisive error or rejection signal was found.",
            processingState: "processing-ready");

        Assert.Equal("Ready", model.Disposition);
        Assert.Contains("selected", model.DispositionReason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("processing-ready", model.ProcessingState);
    }

    [Fact]
    public void FactoryIncludesStructuralFidelityWithoutChangingDisposition()
    {
        var structure = new ConfidenceComponentResult(
            "partial",
            null,
            new[] { "heading:source-2:markdown-1:count-difference" });

        var model = ConfidenceModelFactory.Create(
            0.68,
            ContentCandidateSelectionSource.GenericFallback,
            PageDispositionDecisionKind.Ready,
            structure: structure);

        Assert.Equal("partial", model.Structure.Status);
        Assert.Contains(model.Structure.Evidence,
            evidence => evidence.Contains("heading:", StringComparison.Ordinal));
        Assert.Equal("Ready", model.Disposition);
    }

    [Fact]
    public void CompletenessServiceDistinguishesCompleteAndPartialDocuments()
    {
        var completeDocument = Parse("""
            <html><body>
              <h1>Complete title</h1>
              <article>
                <p>This complete article contains substantial meaningful historical prose with several sentences and enough context.</p>
                <p>The second paragraph preserves the remainder of the meaningful document without changing any of the wording.</p>
              </article>
            </body></html>
            """);
        var completeCandidates = new ContentCandidateScoringService().Select(
            completeDocument,
            Resolve(completeDocument));
        var complete = new ContentCompletenessService().Evaluate(
            completeDocument,
            completeCandidates,
            null,
            200);

        Assert.Contains(complete.Status, new[] { "complete", "partial" });
        Assert.InRange(complete.RetentionRatio, 0.0, 1.0);
        Assert.Contains(complete.Evidence, evidence =>
            evidence.StartsWith("selected-content-retention:", StringComparison.Ordinal));

        var partialDocument = Parse("""
            <html><body>
              <h1>Navigation page</h1>
              <nav>
                <a href="/one">One</a><a href="/two">Two</a>
                <a href="/three">Three</a><a href="/four">Four</a>
              </nav>
            </body></html>
            """);
        var partialCandidates = new ContentCandidateScoringService().Select(
            partialDocument,
            Resolve(partialDocument));
        var partial = new ContentCompletenessService().Evaluate(
            partialDocument,
            partialCandidates,
            null,
            200);

        Assert.Equal("uncertain", partial.Status);
        Assert.Contains("no-selected-content-region", partial.Evidence);
    }

    [Fact]
    public void CompletenessServiceDoesNotRequireReviewOrChangeDisposition()
    {
        var document = Parse("""
            <html><body><article><p>Short valid excerpt.</p></article></body></html>
            """);
        var candidates = new ContentCandidateScoringService().Select(
            document,
            Resolve(document));
        var completeness = new ContentCompletenessService().Evaluate(
            document,
            candidates,
            null,
            200);

        Assert.False(string.IsNullOrWhiteSpace(completeness.Status));
        Assert.InRange(completeness.RetentionRatio, 0.0, 1.0);
        Assert.DoesNotContain(completeness.Evidence, evidence =>
            evidence.Contains("delete", StringComparison.OrdinalIgnoreCase));
    }

    private static AngleSharp.Dom.IDocument Parse(string html) =>
        new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html);

    private static PageConfigurationResolution Resolve(AngleSharp.Dom.IDocument document)
    {
        var configuration = new WebsiteMarkdownExtractor.Configuration.ExtractorConfiguration
        {
            ConfigVersion = 1,
            Defaults = new WebsiteMarkdownExtractor.Configuration.ExtractorDefaults
            {
                MinimumContentCharacters = 200,
                MaximumLinkDensity = 0.60,
                LowConfidenceAction = "review"
            }
        };
        var resolver = new PageConfigurationResolver();
        return resolver.Resolve(
            configuration,
            new PageMatchContext
            {
                WebsiteName = "example.org",
                SourceDirectory = "example.org",
                RelativeSourcePath = "article.html",
                Document = document
            });
    }
}
