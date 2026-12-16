using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Discovery;
using WebsiteMarkdownExtractor.Markdown;

namespace WebsiteMarkdownExtractor.Tests.Reporting;

public sealed class StructuralFidelityServiceTests
{
    [Fact]
    public void PreservedFixtureReportsHeadingsListsQuotesTablesImagesAndPreformattedContent()
    {
        var document = Parse("""
            <html><body>
              <h1>Title</h1>
              <p>Meaningful paragraph.</p>
              <ul><li>One</li><li>Two</li></ul>
              <blockquote>Preserved quotation.</blockquote>
              <table><tr><th>H</th></tr><tr><td>V</td></tr></table>
              <img src="image.jpg" alt="Image">
              <pre>  preformatted text  </pre>
              <strong>Bold</strong>
            </body></html>
            """);
        var markdown = """
            # Title

            Meaningful paragraph.

            - One
            - Two

            > Preserved quotation.

            | H |
            | --- |
            | V |

            ![Image](image.jpg)

            ```
              preformatted text
            ```

            **Bold**
            """;

        var result = new StructuralFidelityService().Evaluate(document, markdown, new[]
        {
            new TableRetentionInfo
            {
                Action = "markdown-table",
                Kind = TableKind.GenuineData,
                Confidence = 0.96
            }
        });

        Assert.Equal("preserved", result.Status);
        Assert.Contains(result.Evidence, evidence => evidence.StartsWith("heading:", StringComparison.Ordinal));
        Assert.Contains(result.Evidence, evidence => evidence.StartsWith("list:", StringComparison.Ordinal));
        Assert.Contains(result.Evidence, evidence => evidence.StartsWith("blockquote:", StringComparison.Ordinal));
        Assert.Contains(result.Evidence, evidence => evidence.StartsWith("table:", StringComparison.Ordinal));
        Assert.Contains(result.Evidence, evidence => evidence.StartsWith("image:", StringComparison.Ordinal));
    }

    [Fact]
    public void ComplexTableRetentionIsReportedAsSafeHtmlNotMarkdownLoss()
    {
        var document = Parse("""
            <html><body>
              <table><tr><td rowspan="2">Complex cell</td><td>Second</td></tr></table>
            </body></html>
            """);

        var result = new StructuralFidelityService().Evaluate(document, """
            <table><tr><td rowspan="2">Complex cell</td><td>Second</td></tr></table>
            """, new[]
        {
            new TableRetentionInfo
            {
                Action = "retain-html",
                Kind = TableKind.Mixed,
                Confidence = 0.86,
                ComplexityFactors = new[] { "rowspan attribute" }
            }
        });

        Assert.Equal("preserved", result.Status);
        Assert.Contains(result.Evidence, evidence =>
            evidence.StartsWith("table:safe-html:", StringComparison.Ordinal));
    }

    [Fact]
    public void MissingStructuralRepresentationIsDistinguishableFromPreservedOutput()
    {
        var document = Parse("""
            <html><body>
              <h1>Title</h1><h2>Section</h2>
              <blockquote>Quotation</blockquote>
              <ul><li>One</li><li>Two</li></ul>
            </body></html>
            """);

        var result = new StructuralFidelityService().Evaluate(
            document,
            "Plain text only.",
            Array.Empty<TableRetentionInfo>());

        Assert.NotEqual("preserved", result.Status);
        Assert.Contains(result.Evidence, evidence =>
            evidence.Contains("count-difference", StringComparison.Ordinal));
    }

    [Fact]
    public void PageWithNoStructuralElementsReportsNotObserved()
    {
        var document = Parse("<html><body><p>Plain paragraph.</p></body></html>");

        var result = new StructuralFidelityService().Evaluate(
            document,
            "Plain paragraph.",
            Array.Empty<TableRetentionInfo>());

        Assert.Equal("preserved", result.Status);
        Assert.Contains(result.Evidence, evidence =>
            evidence.StartsWith("paragraph:", StringComparison.Ordinal));
    }

    private static IHtmlDocument Parse(string html) =>
        (IHtmlDocument)new HtmlParser().ParseDocument(html);
}
