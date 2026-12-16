using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Configuration;
using WebsiteMarkdownExtractor.Html;
using WebsiteMarkdownExtractor.Markdown;
using System.Text.RegularExpressions;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class PageExtractionAnalysis
{
    public PageConfigurationResolution PageConfiguration { get; }
    public ContentCandidateSelectionResult Candidates { get; }
    public ErrorPageClassificationResult Classification { get; }
    public PageTitleDetectionResult Title { get; }
    public ArticleHeaderExtractionResult ArticleHeader { get; }
    public DiscoveredTemplate? Template { get; }
    public BoilerplateDetectionResult Boilerplate { get; }
    public AuthorDateMetadataResult Metadata { get; }
    public LanguageClassificationResult Language { get; }
    public ContentCompletenessResult Completeness { get; }
    public PageDispositionDecision Disposition { get; }
    public IReadOnlyList<string> Diagnostics { get; }

    internal PageExtractionAnalysis(
        PageConfigurationResolution pageConfiguration,
        ContentCandidateSelectionResult candidates,
        ErrorPageClassificationResult classification,
        PageTitleDetectionResult title,
        ArticleHeaderExtractionResult articleHeader,
        DiscoveredTemplate? template,
        BoilerplateDetectionResult boilerplate,
        AuthorDateMetadataResult metadata,
        LanguageClassificationResult language,
        ContentCompletenessResult completeness,
        PageDispositionDecision disposition,
        IReadOnlyList<string> diagnostics)
    {
        PageConfiguration = pageConfiguration;
        Candidates = candidates;
        Classification = classification;
        Title = title;
        ArticleHeader = articleHeader;
        Template = template;
        Boilerplate = boilerplate;
        Metadata = metadata;
        Language = language;
        Completeness = completeness;
        Disposition = disposition;
        Diagnostics = diagnostics;
    }
}

public sealed class PageExtractionOutput
{
    public string Markdown { get; }
    public string SelectedContentHtml { get; }
    public HtmlSanitizationResult Sanitization { get; }
    public IReadOnlyList<TableRetentionInfo> TableConversions { get; }
    public IReadOnlyList<AssetReferenceEvidence> AssetReferences { get; }
    public IReadOnlyList<string> LossLedger { get; }

    internal PageExtractionOutput(
        string markdown,
        string selectedContentHtml,
        HtmlSanitizationResult sanitization,
        IReadOnlyList<TableRetentionInfo> tableConversions,
        IReadOnlyList<AssetReferenceEvidence> assetReferences,
        IReadOnlyList<string> lossLedger)
    {
        Markdown = markdown;
        SelectedContentHtml = selectedContentHtml;
        Sanitization = sanitization;
        TableConversions = tableConversions;
        AssetReferences = assetReferences;
        LossLedger = lossLedger;
    }
}

public sealed class PageExtractionPipeline
{
    private static readonly Regex VisibleWordPattern = new(
        @"[\p{L}\p{N}]+",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private readonly PageConfigurationResolver _configurationResolver = new();
    private readonly ContentCandidateScoringService _candidateScoring = new();
    private readonly ErrorPageClassifier _errorClassifier = new();
    private readonly ArticleHeaderExtractionService _articleHeaderExtractor = new();
    private readonly PageTitleDetectionService _titleDetector = new();
    private readonly BoilerplateDetectionService _boilerplateDetector = new();
    private readonly MetadataExtractionService _metadataExtractor = new();
    private readonly LanguageDetectionService _languageDetector = new();
    private readonly ContentCompletenessService _completenessEvaluator = new();
    private readonly PageDispositionDecisionService _dispositionDecider = new();

    public PageExtractionAnalysis Analyze(
        HtmlDocumentLoadResult page,
        WebsiteHtmlFileInventory website,
        IReadOnlyList<HtmlDocumentLoadResult> loadedPages,
        WebsiteTemplateDiscoveryResult templates,
        ExtractorConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(website);
        ArgumentNullException.ThrowIfNull(loadedPages);
        ArgumentNullException.ThrowIfNull(templates);
        ArgumentNullException.ThrowIfNull(configuration);

        var template = templates.Templates.FirstOrDefault(item =>
            item.PagePaths.Contains(
                page.SourceRelativePath,
                OperatingSystem.IsWindows()
                    ? StringComparer.OrdinalIgnoreCase
                    : StringComparer.Ordinal));
        var pageConfiguration = _configurationResolver.Resolve(
            configuration,
            new PageMatchContext
            {
                WebsiteName = website.Website.Name,
                SourceDirectory = website.Website.SourceDirectory,
                RelativeSourcePath = page.SourceRelativePath,
                TemplateId = template?.TemplateId,
                Document = page.Document
            });
        var document = page.Document
            ?? throw new InvalidOperationException("The extraction pipeline requires a parsed HTML document.");
        var candidates = _candidateScoring.Select(document, pageConfiguration, template);
        var classification = _errorClassifier.Classify(
            page.SourceRelativePath,
            page.Document,
            configuration,
            candidates,
            page.Diagnostics
                .Select(diagnostic => new HtmlDecodingDiagnostic(
                    diagnostic.Message,
                    diagnostic.IsError,
                    diagnostic.RequiresReview))
                .ToArray(),
            template);
        var articleHeader = _articleHeaderExtractor.Extract(document);
        var title = _titleDetector.Detect(
            templates,
            loadedPages,
            page,
            classification,
            candidates,
            pageConfiguration,
            articleHeader);
        var boilerplate = _boilerplateDetector.Detect(
            templates,
            loadedPages,
            page,
            classification,
            candidates,
            pageConfiguration);
        var metadata = _metadataExtractor.Extract(document, pageConfiguration, articleHeader);
        var language = _languageDetector.Detect(document);
        var completeness = _completenessEvaluator.Evaluate(
            document,
            candidates,
            boilerplate,
            configuration.Defaults.MinimumContentCharacters);
        var disposition = _dispositionDecider.Decide(
            candidates,
            classification,
            language,
            configuration.Defaults.LanguageFilter);
        var diagnostics = page.Diagnostics.Select(item => item.Message)
            .Concat(pageConfiguration.Diagnostics)
            .Concat(candidates.Diagnostics)
            .Concat(classification.Diagnostics)
            .Concat(title.Diagnostics)
            .Concat(boilerplate.Diagnostics)
            .Concat(metadata.Evidence.Select(item =>
                $"Metadata evidence: {item.Category}/{item.Signal}: {item.Description}"))
            .Concat(language.Evidence.Select(item => $"{item.Signal}: {item.Description}"))
            .Concat(completeness.Evidence)
            .Append($"Disposition: {disposition.Kind} — {disposition.Reason}")
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new PageExtractionAnalysis(
            pageConfiguration,
            candidates,
            classification,
            title,
            articleHeader,
            template,
            boilerplate,
            metadata,
            language,
            completeness,
            disposition,
            diagnostics);
    }

    public PageExtractionOutput Convert(
        HtmlDocumentLoadResult page,
        PageExtractionAnalysis analysis,
        string sourceRoot,
        bool preserveImages,
        string missingImageAction)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(analysis);
        if (page.Document is not IHtmlDocument sourceDocument)
        {
            throw new InvalidOperationException("Cannot convert a page without a parsed HTML document.");
        }

        var document = sourceDocument.Clone(true) as IHtmlDocument
            ?? new HtmlParser().ParseDocument(sourceDocument.DocumentElement?.OuterHtml ?? string.Empty);
        var sourceBodyText = HtmlTextUtilities.GetVisibleText(sourceDocument.Body);
        var selected = analysis.Candidates.SelectedCandidates.FirstOrDefault();
        var selectedClone = selected is null
            ? null
            : FindClone(document, sourceDocument, selected.Element);
        var headerElements = new List<(IElement Source, IElement? Clone, string Kind)>();
        if (analysis.ArticleHeader.TitleElement is not null &&
            ValuesMatch(analysis.ArticleHeader.Title, analysis.Title.Title))
        {
            headerElements.Add((
                analysis.ArticleHeader.TitleElement,
                FindClone(document, sourceDocument, analysis.ArticleHeader.TitleElement),
                "title"));
        }

        if (analysis.Metadata.CanSeparateHeaderMetadata)
        {
            headerElements.AddRange(analysis.ArticleHeader.MetadataElements.Select(element =>
                (element, FindClone(document, sourceDocument, element), "metadata")));
        }

        if (selected is not null)
        {
            headerElements = headerElements
                .Where(item => !IsAncestorOrSelf(item.Source, selected.Element))
                .ToList();
        }

        var excludedClones = analysis.Boilerplate.ExcludedElements
            .Select(element => FindClone(document, sourceDocument, element))
            .Where(element => element is not null)
            .Cast<IElement>()
            .ToArray();
        var separatedHeaderItems = new List<string>();
        foreach (var headerElement in headerElements)
        {
            if (headerElement.Clone?.Parent is null)
            {
                continue;
            }

            headerElement.Clone.Parent.RemoveChild(headerElement.Clone);
            separatedHeaderItems.Add(
                $"article-header-separated:{headerElement.Kind}:{HtmlTextUtilities.GetVisibleText(headerElement.Source)}");
        }

        foreach (var excludedClone in excludedClones)
        {
            excludedClone.Parent?.RemoveChild(excludedClone);
        }

        if (selected is not null)
        {
            if (selectedClone is null)
            {
                throw new InvalidOperationException("Selected content could not be mapped into the isolated conversion document.");
            }

            document = new HtmlParser().ParseDocument(
                $"<!doctype html><html><body>{selectedClone.OuterHtml}</body></html>");
        }

        foreach (var excludedSelector in analysis.PageConfiguration.Profile.ExcludeSelectors.Value)
        {
            foreach (var element in document.QuerySelectorAll(excludedSelector).ToArray())
            {
                element.Parent?.RemoveChild(element);
            }
        }

        var questionnaireService = new QuestionnaireContentReconstructionService();
        var questionnaireReconstruction = questionnaireService.Reconstruct(document);
        if (questionnaireReconstruction is not null)
        {
            questionnaireService.ReplaceQuestionnaireTable(document, questionnaireReconstruction);
        }

        var selectedContentHtml = document.Body?.InnerHtml ?? string.Empty;
        var beforeSanitizationText = HtmlTextUtilities.GetVisibleText(document.Body);
        var sanitization = new HtmlCleanupService().Sanitize(document);
        document = sanitization.Document;
        selectedContentHtml = document.Body?.InnerHtml ?? string.Empty;
        var sanitizedText = HtmlTextUtilities.GetVisibleText(document.Body);
        var converter = new MarkdownConverter();
        var assetContext = string.IsNullOrWhiteSpace(page.AbsoluteSourcePath)
            ? null
            : new AssetResolutionContext
            {
                SourceRoot = sourceRoot,
                SourceHtmlPath = page.AbsoluteSourcePath
            };
        var markdown = converter.Convert(
            document,
            assetContext,
            missingImageAction,
            preserveImages).Trim();
        if (string.IsNullOrWhiteSpace(markdown) &&
            !string.IsNullOrWhiteSpace(analysis.Title.Title))
        {
            markdown = $"# {analysis.Title.Title}";
        }

        var selectedText = analysis.Candidates.SelectedCandidates.Count == 0
            ? sourceBodyText
            : string.Join(
                "\n",
                analysis.Candidates.SelectedCandidates.Select(candidate =>
                    HtmlTextUtilities.GetVisibleText(candidate.Element)));
        var excludedText = string.Join(
            " ",
            analysis.Boilerplate.ExcludedElements.Select(HtmlTextUtilities.GetVisibleText));
        var excludedItems = new List<string>();
        excludedItems.AddRange(separatedHeaderItems);
        if (selected is not null)
        {
            excludedItems.Add(
                $"candidate-selection:{selected.MatchedSelector ?? selected.Element.LocalName}");
        }

        if (questionnaireReconstruction is not null)
        {
            excludedItems.Add(
                $"questionnaire-reconstruction:questions={questionnaireReconstruction.QuestionCount}:choices={questionnaireReconstruction.ChoiceCount}");
        }

        excludedItems.AddRange(analysis.Boilerplate.Decisions
            .Select(decision =>
                $"boilerplate-{decision.Disposition}:{decision.ElementPath}:{decision.Confidence}:{string.Join("|", decision.Evidence.Select(item => item.Signal))}"));
        excludedItems.AddRange(analysis.PageConfiguration.Profile.ExcludeSelectors.Value
            .Select(selector => $"configured-exclusion:{selector}"));
        var sourceWords = GetWordCounts(sourceBodyText);
        var selectedWords = GetWordCounts(selectedText);
        var preSanitizationWords = GetWordCounts(beforeSanitizationText);
        var sanitizedWords = GetWordCounts(sanitizedText);
        var markdownDocument = new HtmlParser().ParseDocument(markdown);
        var markdownWords = GetWordCounts(HtmlTextUtilities.GetVisibleText(markdownDocument.Body));
        var lossLedger = excludedItems.Concat(new[]
        {
            $"decoded-source-visible-characters:{sourceBodyText.Length}",
            $"selected-region-visible-characters:{selectedText.Length}",
            $"candidate-selection-outside-visible-characters:{Math.Max(0, sourceBodyText.Length - selectedText.Length)}",
            $"explicitly-excluded-visible-characters:{excludedText.Length}",
            $"after-exclusions-visible-characters:{beforeSanitizationText.Length}",
            $"post-sanitization-visible-characters:{sanitizedText.Length}",
            $"markdown-characters:{markdown.Length}",
            $"candidate-selection-omitted-word-count:{CountMissingWords(sourceWords, selectedWords)}",
            $"candidate-selection-omitted-words:{string.Join(",", GetMissingWords(sourceWords, selectedWords))}",
            $"sanitization-omitted-word-count:{CountMissingWords(preSanitizationWords, sanitizedWords)}",
            $"sanitization-omitted-words:{string.Join(",", GetMissingWords(preSanitizationWords, sanitizedWords))}",
            $"converter-omitted-word-count:{CountMissingWords(sanitizedWords, markdownWords)}",
            $"converter-omitted-words:{string.Join(",", GetMissingWords(sanitizedWords, markdownWords))}"
        })
            .ToArray();

        return new PageExtractionOutput(
            markdown,
            selectedContentHtml,
            sanitization.Sanitization,
            converter.TableConversions,
            converter.AssetReferences,
            lossLedger);
    }

    private static IElement? FindClone(
        IHtmlDocument cloneDocument,
        IHtmlDocument sourceDocument,
        IElement sourceElement)
    {
        var childIndexes = new Stack<int>();
        INode current = sourceElement;
        while (!ReferenceEquals(current, sourceDocument))
        {
            var parent = current.Parent;
            if (parent is null)
            {
                return null;
            }

            var childIndex = -1;
            for (var index = 0; index < parent.ChildNodes.Length; index++)
            {
                if (ReferenceEquals(parent.ChildNodes[index], current))
                {
                    childIndex = index;
                    break;
                }
            }

            if (childIndex < 0)
            {
                return null;
            }

            childIndexes.Push(childIndex);
            current = parent;
        }

        INode cloned = cloneDocument;
        while (childIndexes.Count > 0)
        {
            var index = childIndexes.Pop();
            if (index >= cloned.ChildNodes.Length)
            {
                return null;
            }

            cloned = cloned.ChildNodes[index];
        }

        return cloned as IElement;
    }

    private static bool IsAncestorOrSelf(IElement ancestor, IElement element)
    {
        for (IElement? current = element; current is not null; current = current.ParentElement)
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ValuesMatch(string? first, string? second) =>
        string.Equals(
            Regex.Replace(first ?? "", @"\s+", " ", RegexOptions.CultureInvariant).Trim(),
            Regex.Replace(second ?? "", @"\s+", " ", RegexOptions.CultureInvariant).Trim(),
            StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, int> GetWordCounts(string text)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var separatedText = Regex.Replace(
            text,
            @"(?<=[\p{Ll}])(?=[\p{Lu}\p{N}])|(?<=[\p{Lu}])(?=[\p{Lu}][\p{Ll}])|(?<=[\p{N}])(?=[\p{L}])",
            " ",
            RegexOptions.CultureInvariant);
        foreach (Match match in VisibleWordPattern.Matches(separatedText))
        {
            counts.TryGetValue(match.Value, out var count);
            counts[match.Value] = count + 1;
        }

        return counts;
    }

    private static int CountMissingWords(
        IReadOnlyDictionary<string, int> expected,
        IReadOnlyDictionary<string, int> actual)
    {
        return GetMissingWords(expected, actual)
            .Sum(word => expected[word] - actual.GetValueOrDefault(word));
    }

    private static IReadOnlyList<string> GetMissingWords(
        IReadOnlyDictionary<string, int> expected,
        IReadOnlyDictionary<string, int> actual)
    {
        return expected
            .Where(pair => pair.Value > actual.GetValueOrDefault(pair.Key))
            .Select(pair => pair.Key)
            .OrderBy(word => word, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
