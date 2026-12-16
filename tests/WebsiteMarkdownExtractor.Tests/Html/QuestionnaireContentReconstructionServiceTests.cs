using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Html;
using WebsiteMarkdownExtractor.Markdown;

namespace WebsiteMarkdownExtractor.Tests.Html;

public sealed class QuestionnaireContentReconstructionServiceTests
{
    [Fact]
    public void ReconstructPreservesQuestionsAndChoicesWithoutInteractiveFormMachinery()
    {
        const string source = """
            <!doctype html>
            <html><body>
              <form action="/submit" onsubmit="return false">
                <table onclick="run()">
                  <tr><td>1. Which statement is true?</td></tr>
                  <tr><td><label><input type="radio" name="q1" value="first" checked> First visible choice</label></td></tr>
                  <tr><td><input type="checkbox" name="q1" value="second"> Second visible choice</td></tr>
                  <tr><td>2. Which amount is described?</td></tr>
                  <tr><td><input type="text" name="answer" value="do not include this response"><input type="button" value="A" onclick="run()"> 500 years</td></tr>
                  <tr><td><input type="text" name="answer"><input type="button" value="B"> 1000 years</td></tr>
                </table>
                <input type="submit" value="Submit answers">
                <button type="reset">Reset</button>
                <script>run()</script>
              </form>
            </body></html>
            """;
        var document = new HtmlParser().ParseDocument(source);
        var service = new QuestionnaireContentReconstructionService();

        var reconstruction = Assert.IsType<QuestionnaireContentReconstructionResult>(
            service.Reconstruct(document));

        Assert.Equal(2, reconstruction.QuestionCount);
        Assert.Equal(4, reconstruction.ChoiceCount);
        Assert.Contains("1. Which statement is true?", reconstruction.Markdown, StringComparison.Ordinal);
        Assert.Contains("First visible choice", reconstruction.Markdown, StringComparison.Ordinal);
        Assert.Contains("Second visible choice", reconstruction.Markdown, StringComparison.Ordinal);
        Assert.Contains("A. 500 years", reconstruction.Markdown, StringComparison.Ordinal);
        Assert.Contains("B. 1000 years", reconstruction.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("do not include this response", reconstruction.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("checked", reconstruction.Markdown, StringComparison.OrdinalIgnoreCase);

        Assert.True(service.ReplaceQuestionnaireTable(document, reconstruction));
        var sanitized = new HtmlCleanupService().Sanitize(document).Document;
        Assert.Empty(sanitized.QuerySelectorAll(
            "form, input, button, select, textarea, script, iframe, object, embed"));
        Assert.DoesNotContain("action=", sanitized.Body!.InnerHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick=", sanitized.Body.InnerHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onsubmit=", sanitized.Body.InnerHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("First visible choice", sanitized.Body.TextContent, StringComparison.Ordinal);
        Assert.Contains("1000 years", sanitized.Body.TextContent, StringComparison.Ordinal);

        var markdown = new MarkdownConverter().Convert(sanitized);
        Assert.Contains("First visible choice", markdown, StringComparison.Ordinal);
        Assert.Contains("A. 500 years", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void ReconstructHandlesMissingLabelsAndNestedTablesWithoutDuplicatingNestedRows()
    {
        const string source = """
            <!doctype html>
            <html><body>
              <form>
                <table>
                  <tr><td>1. Pick a visible option.</td></tr>
                  <tr><td><input type="radio" name="q1" value="Yes"></td></tr>
                  <tr><td>2. Read the supporting note.
                    <table><tr><td>Nested context remains readable.</td></tr></table>
                  </td></tr>
                  <tr><td><input type="checkbox" name="q2" value="Text answer">Choice text without a label</td></tr>
                  <tr><td>3. Which selection is available?</td></tr>
                  <tr><td><select><option>First option</option><option>Second option</option></select></td></tr>
                </table>
              </form>
            </body></html>
            """;
        var document = new HtmlParser().ParseDocument(source);
        var service = new QuestionnaireContentReconstructionService();

        var reconstruction = Assert.IsType<QuestionnaireContentReconstructionResult>(
            service.Reconstruct(document));

        Assert.Equal(3, reconstruction.QuestionCount);
        Assert.Contains("Yes", reconstruction.Markdown, StringComparison.Ordinal);
        Assert.Contains("Choice text without a label", reconstruction.Markdown, StringComparison.Ordinal);
        Assert.Contains("First option / Second option", reconstruction.Markdown, StringComparison.Ordinal);
        Assert.Equal(
            1,
            reconstruction.Markdown.Split("Nested context remains readable.", StringSplitOptions.None).Length - 1);
        Assert.True(service.ReplaceQuestionnaireTable(document, reconstruction));
        Assert.Empty(document.QuerySelectorAll("table, form, input, select"));
        Assert.Contains("Nested context remains readable.", document.Body!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ReconstructDoesNotConvertOrdinaryTablesOrSingleQuestionForms()
    {
        var parser = new HtmlParser();
        var ordinaryTable = parser.ParseDocument(
            "<html><body><table><tr><td>1. A numbered data value</td><td>100</td></tr></table></body></html>");
        var singleQuestion = parser.ParseDocument(
            "<html><body><table><tr><td>1. One question?</td></tr><tr><td><input type='radio'>One choice</td></tr></table></body></html>");
        var service = new QuestionnaireContentReconstructionService();

        Assert.Null(service.Reconstruct(ordinaryTable));
        Assert.Null(service.Reconstruct(singleQuestion));
    }

    [Fact]
    public async Task ExtractionPipelineReconstructsDetectedQuestionnaireBeforeSanitization()
    {
        var temp = Path.Combine(Path.GetTempPath(), "wme-questionnaire-pipeline-" + Guid.NewGuid().ToString("N"));
        var sourceRoot = Path.Combine(temp, "source");
        var websiteRoot = Path.Combine(sourceRoot, "fixture.org");
        Directory.CreateDirectory(websiteRoot);
        var sourcePath = Path.Combine(websiteRoot, "quiz.html");
        const string source = """
            <!doctype html><html><body>
              <main>
                <form action="/submit" onsubmit="return false">
                  <table onclick="run()">
                    <tr><td>1. Which statement is true?</td></tr>
                    <tr><td><input type="radio" name="q1" value="a"> First choice</td></tr>
                    <tr><td><input type="radio" name="q1" value="b"> Second choice</td></tr>
                    <tr><td>2. Which amount is described?</td></tr>
                    <tr><td><input type="text" name="q2"><input type="button" value="A"> 500 years</td></tr>
                    <tr><td><input type="text" name="q2"><input type="button" value="B"> 1000 years</td></tr>
                  </table>
                  <input type="submit" value="Submit">
                </form>
              </main>
            </body></html>
            """;
        File.WriteAllText(sourcePath, source);
        var originalBytes = File.ReadAllBytes(sourcePath);

        try
        {
            var configuration = new ExtractorConfiguration
            {
                ConfigVersion = YamlConfigurationLoader.SupportedConfigVersion,
                Websites = new List<WebsiteConfiguration>
                {
                    new()
                    {
                        Name = "fixture.org",
                        Match = new WebsiteMatchConfiguration
                        {
                            SourceDirectories = new List<string> { "fixture.org" }
                        }
                    }
                }
            };
            var collection = new WebsiteDiscoveryService().Discover(sourceRoot, configuration);
            var inventory = Assert.Single(new HtmlFileDiscoveryService().Discover(collection).Websites);
            var loader = new HtmlDocumentLoader();
            var pages = new List<HtmlDocumentLoadResult>();
            foreach (var file in inventory.HtmlFiles)
            {
                pages.Add(await loader.LoadAsync(file, inventory.Website, configuration));
            }

            var templates = new TemplateDiscoveryService().Discover(inventory, pages);
            var page = Assert.Single(pages);
            var pipeline = new PageExtractionPipeline();
            var analysis = pipeline.Analyze(page, inventory, pages, templates, configuration);
            var output = pipeline.Convert(
                page,
                analysis,
                sourceRoot,
                preserveImages: false,
                missingImageAction: "preserve");

            Assert.Contains("1. Which statement is true?", output.Markdown, StringComparison.Ordinal);
            Assert.Contains("First choice", output.Markdown, StringComparison.Ordinal);
            Assert.Contains("A. 500 years", output.Markdown, StringComparison.Ordinal);
            Assert.DoesNotContain("form", output.SelectedContentHtml, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("<input", output.SelectedContentHtml, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("<script", output.SelectedContentHtml, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(output.LossLedger, item =>
                item.StartsWith("questionnaire-reconstruction:questions=2:choices=4", StringComparison.Ordinal));
            Assert.Equal(originalBytes, File.ReadAllBytes(sourcePath));
        }
        finally
        {
            if (Directory.Exists(temp))
            {
                Directory.Delete(temp, recursive: true);
            }
        }
    }
}
