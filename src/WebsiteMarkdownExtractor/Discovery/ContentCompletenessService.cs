using AngleSharp.Dom;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class ContentCompletenessService
{
    public ContentCompletenessResult Evaluate(
        IDocument document,
        ContentCandidateSelectionResult candidates,
        BoilerplateDetectionResult? boilerplate,
        int minimumContentCharacters)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(candidates);

        var evidence = new List<string>();
        var body = document.Body ?? document.DocumentElement;
        if (body is null)
        {
            return new ContentCompletenessResult(
                "uncertain",
                0,
                new[] { "source-body-unavailable" });
        }

        var sourceText = GetMeaningfulSourceText(body, boilerplate);
        var selectedText = string.Join(
            "\n",
            candidates.SelectedCandidates
                .Select(candidate => HtmlTextUtilities.GetVisibleText(candidate.Element)));

        if (candidates.SelectedCandidates.Count == 0)
        {
            evidence.Add("no-selected-content-region");
            return new ContentCompletenessResult(
                "uncertain",
                0,
                evidence);
        }

        var selectedLength = HtmlTextUtilities.NormalizeWhitespace(selectedText).Length;
        var sourceLength = HtmlTextUtilities.NormalizeWhitespace(sourceText).Length;
        var ratio = sourceLength == 0
            ? (selectedLength == 0 ? 1.0 : 0.0)
            : Math.Clamp((double)selectedLength / sourceLength, 0, 1);

        evidence.Add($"selected-content-retention:{ratio:P0}");

        if (selectedLength < Math.Max(80, minimumContentCharacters / 2))
            evidence.Add("selected-content-is-short");

        var firstOutsideSelected = FindOutsideSelectedText(body, candidates);
        if (!string.IsNullOrWhiteSpace(firstOutsideSelected))
            evidence.Add("source-text-outside-selected-region");

        var headings = body.QuerySelectorAll("h1, h2, h3");
        var missingHeadings = headings
            .Where(heading => !CandidatesContain(candidates, heading))
            .Select(heading => HtmlTextUtilities.GetVisibleText(heading))
            .Where(text => text.Length > 0)
            .Take(3)
            .ToArray();
        foreach (var heading in missingHeadings)
            evidence.Add($"heading-outside-selected-region:{heading}");

        if (ratio >= 0.80 &&
            missingHeadings.Length == 0 &&
            selectedLength >= Math.Max(80, minimumContentCharacters / 2))
        {
            return new ContentCompletenessResult("complete", ratio, evidence);
        }

        if (ratio >= 0.50)
            return new ContentCompletenessResult("partial", ratio, evidence);

        return new ContentCompletenessResult("uncertain", ratio, evidence);
    }

    private static string GetMeaningfulSourceText(
        IElement body,
        BoilerplateDetectionResult? boilerplate)
    {
        var clone = body.Clone(true) as IElement;
        if (clone is null)
            return HtmlTextUtilities.GetVisibleText(body);

        if (boilerplate is not null)
        {
            foreach (var decision in boilerplate.ExcludedElements)
            {
                var path = FindElementByPath(clone, decision);
                path?.Remove();
            }
        }

        return HtmlTextUtilities.GetVisibleText(clone);
    }

    private static IElement? FindElementByPath(IElement clone, IElement original)
    {
        var tag = original.TagName;
        var id = original.Id;
        if (!string.IsNullOrWhiteSpace(id))
            return clone.QuerySelector($"#{id}");

        var originalText = HtmlTextUtilities.GetVisibleText(original);
        return clone.QuerySelectorAll(tag)
            .FirstOrDefault(candidate =>
                string.Equals(
                    HtmlTextUtilities.GetVisibleText(candidate),
                    originalText,
                    StringComparison.Ordinal));
    }

    private static string FindOutsideSelectedText(
        IElement body,
        ContentCandidateSelectionResult candidates)
    {
        var selected = candidates.SelectedCandidates
            .Select(candidate => candidate.Element)
            .ToArray();
        if (selected.Length == 0)
            return HtmlTextUtilities.GetVisibleText(body);

        var outside = body.Clone(true) as IElement;
        if (outside is null)
            return string.Empty;

        foreach (var candidate in selected)
        {
            var cloneCandidate = FindElementByContentPath(outside, candidate);
            cloneCandidate?.Remove();
        }

        return HtmlTextUtilities.GetVisibleText(outside);
    }

    private static IElement? FindElementByContentPath(
        IElement clone,
        IElement original)
    {
        var originalText = HtmlTextUtilities.GetVisibleText(original);
        if (string.IsNullOrWhiteSpace(originalText))
            return null;
        return clone.QuerySelectorAll(original.TagName)
            .FirstOrDefault(candidate =>
                string.Equals(
                    HtmlTextUtilities.GetVisibleText(candidate),
                    originalText,
                    StringComparison.Ordinal));
    }

    private static bool CandidatesContain(
        ContentCandidateSelectionResult candidates,
        IElement heading)
    {
        return candidates.SelectedCandidates.Any(candidate =>
            ReferenceEquals(candidate.Element, heading) ||
            candidate.Element.Contains(heading));
    }
}
