using System.Text;
using AngleSharp.Dom;

namespace WebsiteMarkdownExtractor.Configuration;

public sealed class PageMatchContext
{
    public string? WebsiteName { get; init; }
    public string? Hostname { get; init; }
    public string? SourceDirectory { get; init; }
    public string? RelativeSourcePath { get; init; }
    public string? TemplateId { get; init; }
    public IReadOnlyDictionary<string, string> Metadata { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public string? CanonicalUrl { get; init; }
    public string? OriginalUrl { get; init; }
    public IDocument? Document { get; init; }
}

public enum ConfigurationResolutionStatus
{
    Resolved,
    NoWebsiteMatch,
    Ambiguous
}

public sealed record ResolvedValue<T>(T Value, string Source);

public sealed class ResolvedExtractionProfile
{
    public ResolvedValue<IReadOnlyList<string>> ContentSelectors { get; }
    public ResolvedValue<ContentSelectionConfiguration?> ContentSelection { get; }
    public ResolvedValue<IReadOnlyList<string>> TitleSelectors { get; }
    public ResolvedValue<string?> PageTitle { get; }
    public ResolvedValue<string?> BrandingPattern { get; }
    public ResolvedValue<IReadOnlyList<string>> AuthorSelectors { get; }
    public ResolvedValue<IReadOnlyList<string>> DateSelectors { get; }
    public ResolvedValue<IReadOnlyList<string>> PublicationSelectors { get; }
    public ResolvedValue<IReadOnlyList<string>> ExcludeSelectors { get; }
    public ResolvedValue<bool> RequireContentMatch { get; }

    internal ResolvedExtractionProfile(
        ResolvedValue<IReadOnlyList<string>> contentSelectors,
        ResolvedValue<ContentSelectionConfiguration?> contentSelection,
        ResolvedValue<IReadOnlyList<string>> titleSelectors,
        ResolvedValue<string?> pageTitle,
        ResolvedValue<string?> brandingPattern,
        ResolvedValue<IReadOnlyList<string>> authorSelectors,
        ResolvedValue<IReadOnlyList<string>> dateSelectors,
        ResolvedValue<IReadOnlyList<string>> publicationSelectors,
        ResolvedValue<IReadOnlyList<string>> excludeSelectors,
        ResolvedValue<bool> requireContentMatch)
    {
        ContentSelectors = contentSelectors;
        ContentSelection = contentSelection;
        TitleSelectors = titleSelectors;
        PageTitle = pageTitle;
        BrandingPattern = brandingPattern;
        AuthorSelectors = authorSelectors;
        DateSelectors = dateSelectors;
        PublicationSelectors = publicationSelectors;
        ExcludeSelectors = excludeSelectors;
        RequireContentMatch = requireContentMatch;
    }
}

public sealed class PageConfigurationResolution
{
    public ConfigurationResolutionStatus Status { get; }
    public WebsiteConfiguration? Website { get; }
    public IReadOnlyList<string> MatchingRules { get; }
    public IReadOnlyList<string> Diagnostics { get; }
    public ResolvedValue<ExtractorDefaults> Defaults { get; }
    public ResolvedValue<string> OutputMode { get; }
    public ResolvedExtractionProfile Profile { get; }
    public IReadOnlyList<string> MatchedContentSelectors { get; }
    public IReadOnlyList<string> FailedContentSelectors { get; }
    public IReadOnlyList<IElement> ContentCandidates { get; }
    public bool NeedsReview { get; }

    internal PageConfigurationResolution(
        ConfigurationResolutionStatus status,
        WebsiteConfiguration? website,
        IReadOnlyList<string> matchingRules,
        IReadOnlyList<string> diagnostics,
        ExtractorDefaults defaults,
        ResolvedExtractionProfile profile,
        IReadOnlyList<string> matchedContentSelectors,
        IReadOnlyList<string> failedContentSelectors,
        IReadOnlyList<IElement> contentCandidates,
        bool needsReview)
    {
        Status = status;
        Website = website;
        MatchingRules = matchingRules;
        Diagnostics = diagnostics;
        Defaults = new ResolvedValue<ExtractorDefaults>(defaults, "defaults");
        OutputMode = website?.Output?.Mode is { } outputMode
            ? new ResolvedValue<string>(outputMode, $"website:{website.Name}.output.mode")
            : new ResolvedValue<string>(defaults.OutputMode, "defaults.outputMode");
        Profile = profile;
        MatchedContentSelectors = matchedContentSelectors;
        FailedContentSelectors = failedContentSelectors;
        ContentCandidates = contentCandidates;
        NeedsReview = needsReview;
    }
}

public sealed class PageConfigurationResolver
{
    public PageConfigurationResolution Resolve(
        ExtractorConfiguration configuration,
        PageMatchContext page)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(page);

        var defaults = configuration.Defaults ??
                       throw new InvalidOperationException("Configuration defaults must not be null.");
        var websiteMatches = (configuration.Websites ?? new List<WebsiteConfiguration>())
            .Where(website => website is not null && MatchesWebsite(website, page))
            .ToArray();

        if (websiteMatches.Length == 0)
        {
            return CreateResult(
                ConfigurationResolutionStatus.NoWebsiteMatch,
                website: null,
                Array.Empty<string>(),
                new[] { "No configured website matched the page identity." },
                defaults,
                new ResolvedExtractionProfile(
                    EmptyValue("unconfigured"),
                    new ResolvedValue<ContentSelectionConfiguration?>(null, "unconfigured"),
                    EmptyValue("unconfigured"),
                    new ResolvedValue<string?>(null, "unconfigured"),
                    new ResolvedValue<string?>(null, "unconfigured"),
                    EmptyValue("unconfigured"),
                    EmptyValue("unconfigured"),
                    EmptyValue("unconfigured"),
                    EmptyValue("unconfigured"),
                    new ResolvedValue<bool>(false, "default")),
                page,
                needsReview: false);
        }

        if (websiteMatches.Length > 1)
        {
            var names = websiteMatches.Select(website => website.Name ?? "(unnamed)").Order(StringComparer.Ordinal);
            return CreateResult(
                ConfigurationResolutionStatus.Ambiguous,
                website: null,
                Array.Empty<string>(),
                new[] { $"Page identity matches multiple websites: {string.Join(", ", names)}." },
                defaults,
                new ResolvedExtractionProfile(
                    EmptyValue("unresolved"),
                    new ResolvedValue<ContentSelectionConfiguration?>(null, "unresolved"),
                    EmptyValue("unresolved"),
                    new ResolvedValue<string?>(null, "unresolved"),
                    new ResolvedValue<string?>(null, "unresolved"),
                    EmptyValue("unresolved"),
                    EmptyValue("unresolved"),
                    EmptyValue("unresolved"),
                    EmptyValue("unresolved"),
                    new ResolvedValue<bool>(false, "unresolved")),
                page,
                needsReview: true);
        }

        var website = websiteMatches[0];
        var overrides = (website.Overrides ?? new List<PageOverrideConfiguration>())
            .Select((pageOverride, index) => new OverrideCandidate(pageOverride, index))
            .Where(candidate => MatchesOverride(candidate.Configuration, page))
            .OrderByDescending(candidate => candidate.Specificity)
            .ToArray();
        var matchingRules = (website.Rules ?? new List<WebsiteRuleConfiguration>())
            .Select((rule, index) => new RuleCandidate(rule, index))
            .Where(candidate => MatchesRule(candidate.Configuration.Match, page))
            .OrderByDescending(candidate => candidate.Specificity)
            .ThenBy(candidate => candidate.Configuration.Name ?? string.Empty, StringComparer.Ordinal)
            .ToArray();

        var conflicts = FindAmbiguities(overrides, matchingRules, website.Name ?? "(unnamed)");
        if (conflicts.Count > 0)
        {
            return CreateResult(
                ConfigurationResolutionStatus.Ambiguous,
                website,
                matchingRules.Select(candidate => candidate.DisplayName).ToArray(),
                conflicts,
                defaults,
                new ResolvedExtractionProfile(
                    EmptyValue("unresolved"),
                    new ResolvedValue<ContentSelectionConfiguration?>(null, "unresolved"),
                    EmptyValue("unresolved"),
                    new ResolvedValue<string?>(null, "unresolved"),
                    new ResolvedValue<string?>(null, "unresolved"),
                    EmptyValue("unresolved"),
                    EmptyValue("unresolved"),
                    EmptyValue("unresolved"),
                    EmptyValue("unresolved"),
                    new ResolvedValue<bool>(false, "unresolved")),
                page,
                needsReview: true);
        }

        var layers = CreateLayers(configuration, website, overrides, matchingRules);
        var profile = ResolveProfile(layers);
        var selectors = GetContentSelectors(profile);
        var selection = profile.ContentSelection.Value;
        var mode = selection?.Mode ?? "first-match";
        var evaluation = EvaluateContentSelectors(selectors, mode, page.Document);
        var failedSelectors = selectors
            .Where(selector => !evaluation.MatchedSelectors.Contains(selector, StringComparer.Ordinal))
            .ToArray();
        var needsReview = profile.RequireContentMatch.Value && evaluation.MatchedSelectors.Count == 0;
        var diagnostics = new List<string>();
        if (needsReview)
        {
            diagnostics.Add(
                $"Required content selectors did not match; page is marked NEEDS-REVIEW. Failed selectors: " +
                $"{string.Join(", ", failedSelectors)}.");
        }

        var selectedRuleNames = matchingRules.Select(candidate => candidate.DisplayName).ToArray();
        return new PageConfigurationResolution(
            ConfigurationResolutionStatus.Resolved,
            website,
            selectedRuleNames,
            diagnostics,
            defaults,
            profile,
            evaluation.MatchedSelectors,
            failedSelectors,
            needsReview ? Array.Empty<IElement>() : evaluation.Candidates,
            needsReview);
    }

    private static PageConfigurationResolution CreateResult(
        ConfigurationResolutionStatus status,
        WebsiteConfiguration? website,
        IReadOnlyList<string> matchingRules,
        IReadOnlyList<string> diagnostics,
        ExtractorDefaults defaults,
        ResolvedExtractionProfile profile,
        PageMatchContext page,
        bool needsReview)
    {
        var evaluation = EvaluateContentSelectors(GetContentSelectors(profile), "first-match", page.Document);
        var failed = GetContentSelectors(profile)
            .Where(selector => !evaluation.MatchedSelectors.Contains(selector, StringComparer.Ordinal))
            .ToArray();
        return new PageConfigurationResolution(
            status,
            website,
            matchingRules,
            diagnostics,
            defaults,
            profile,
            evaluation.MatchedSelectors,
            failed,
            Array.Empty<IElement>(),
            needsReview);
    }

    private static bool MatchesWebsite(WebsiteConfiguration website, PageMatchContext page)
    {
        if (!string.IsNullOrWhiteSpace(page.WebsiteName))
        {
            return string.Equals(website.Name, page.WebsiteName, StringComparison.OrdinalIgnoreCase);
        }

        var match = website.Match;
        if (match is null)
        {
            return false;
        }

        return match.Hostnames.Any(hostname => EqualsHostname(hostname, page.Hostname)) ||
               match.SourceDirectories.Any(directory => EqualsPath(directory, page.SourceDirectory));
    }

    private static bool MatchesOverride(PageOverrideConfiguration pageOverride, PageMatchContext page)
    {
        var pattern = pageOverride.Match?.Path;
        return !string.IsNullOrWhiteSpace(pattern) &&
               !string.IsNullOrWhiteSpace(page.RelativeSourcePath) &&
               MatchesPathGlob(pattern, page.RelativeSourcePath);
    }

    private static bool MatchesRule(RuleMatchConfiguration? match, PageMatchContext page)
    {
        if (match is null)
        {
            return false;
        }

        return MatchesAny(match.SourceDirectories, directory => EqualsPath(directory, page.SourceDirectory)) &&
               MatchesAny(match.Hostnames, hostname => EqualsHostname(hostname, page.Hostname)) &&
               MatchesAny(match.Paths, pattern =>
                   !string.IsNullOrWhiteSpace(page.RelativeSourcePath) &&
                   MatchesPathGlob(pattern, page.RelativeSourcePath)) &&
               MatchesAny(match.FileNames, filename => EqualsText(filename, GetFileName(page.RelativeSourcePath))) &&
               MatchesAny(match.FileExtensions, extension => EqualsText(NormalizeExtension(extension), GetExtension(page.RelativeSourcePath))) &&
               MatchesAny(match.TemplateIds, templateId => EqualsText(templateId, page.TemplateId)) &&
               MatchesAny(match.Selectors, selector => page.Document?.QuerySelector(selector) is not null) &&
               MatchesAny(match.Ids, id => page.Document?.GetElementById(id) is not null) &&
               MatchesAny(match.ClassTokens, classToken =>
                   page.Document?.All.Any(element => element.ClassList.Contains(classToken)) == true) &&
               MatchesMetadata(match.Metadata, page.Metadata) &&
               MatchesAny(match.CanonicalUrls, url => EqualsUrl(url, page.CanonicalUrl)) &&
               MatchesAny(match.OriginalUrls, url => EqualsUrl(url, page.OriginalUrl));
    }

    private static bool MatchesMetadata(
        IReadOnlyDictionary<string, string>? expected,
        IReadOnlyDictionary<string, string>? actual)
    {
        if (expected is null || expected.Count == 0)
        {
            return true;
        }

        return actual is not null && expected.All(pair =>
            actual.Any(actualPair =>
                string.Equals(actualPair.Key, pair.Key, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(actualPair.Value, pair.Value, StringComparison.Ordinal)));
    }

    private static bool MatchesAny(IEnumerable<string>? values, Func<string, bool> predicate) =>
        values is null || !values.Any() || values.Any(value => predicate(value));

    private static bool EqualsHostname(string expected, string? actual) =>
        string.Equals(NormalizeHostname(expected), NormalizeHostname(actual), StringComparison.OrdinalIgnoreCase);

    private static string? NormalizeHostname(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().TrimEnd('.');

    private static bool EqualsPath(string expected, string? actual) =>
        string.Equals(NormalizePath(expected), NormalizePath(actual), StringComparison.OrdinalIgnoreCase);

    private static string? NormalizePath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Replace('\\', '/').Trim('/');
        try
        {
            return normalized.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            return normalized;
        }
    }

    private static bool EqualsText(string expected, string? actual) =>
        string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase);

    private static string? GetFileName(string? path)
    {
        var normalized = NormalizePath(path);
        if (normalized is null)
        {
            return null;
        }

        var separator = normalized.LastIndexOf('/');
        return separator < 0 ? normalized : normalized[(separator + 1)..];
    }

    private static string? GetExtension(string? path)
    {
        var filename = GetFileName(path);
        if (filename is null)
        {
            return null;
        }

        var dot = filename.LastIndexOf('.');
        return dot < 0 ? string.Empty : filename[dot..];
    }

    private static string NormalizeExtension(string extension) =>
        extension.StartsWith('.') ? extension : $".{extension}";

    private static bool EqualsUrl(string expected, string? actual)
    {
        if (actual is null ||
            !Uri.TryCreate(expected, UriKind.Absolute, out var expectedUri) ||
            !Uri.TryCreate(actual, UriKind.Absolute, out var actualUri))
        {
            return false;
        }

        return Uri.Compare(
                   expectedUri,
                   actualUri,
                   UriComponents.SchemeAndServer,
                   UriFormat.UriEscaped,
                   StringComparison.OrdinalIgnoreCase) == 0 &&
               Uri.Compare(
                   expectedUri,
                   actualUri,
                   UriComponents.PathAndQuery | UriComponents.Fragment,
                   UriFormat.UriEscaped,
                   StringComparison.Ordinal) == 0;
    }

    private static bool MatchesPathGlob(string pattern, string path)
    {
        var patternSegments = NormalizePath(pattern)!.Split('/');
        var pathSegments = NormalizePath(path)!.Split('/');
        var memo = new Dictionary<(int PatternIndex, int PathIndex), bool>();

        return MatchSegments(0, 0);

        bool MatchSegments(int patternIndex, int pathIndex)
        {
            if (memo.TryGetValue((patternIndex, pathIndex), out var cached))
            {
                return cached;
            }

            bool result;
            if (patternIndex == patternSegments.Length)
            {
                result = pathIndex == pathSegments.Length;
            }
            else if (patternSegments[patternIndex] == "**")
            {
                result = MatchSegments(patternIndex + 1, pathIndex) ||
                         (pathIndex < pathSegments.Length && MatchSegments(patternIndex, pathIndex + 1));
            }
            else
            {
                result = pathIndex < pathSegments.Length &&
                         MatchesSegment(patternSegments[patternIndex], pathSegments[pathIndex]) &&
                         MatchSegments(patternIndex + 1, pathIndex + 1);
            }

            memo[(patternIndex, pathIndex)] = result;
            return result;
        }
    }

    private static bool MatchesSegment(string pattern, string value)
    {
        var memo = new Dictionary<(int PatternIndex, int ValueIndex), bool>();
        return Match(0, 0);

        bool Match(int patternIndex, int valueIndex)
        {
            if (memo.TryGetValue((patternIndex, valueIndex), out var cached))
            {
                return cached;
            }

            bool result;
            if (patternIndex == pattern.Length)
            {
                result = valueIndex == value.Length;
            }
            else if (pattern[patternIndex] == '*')
            {
                result = Match(patternIndex + 1, valueIndex) ||
                         (valueIndex < value.Length && Match(patternIndex, valueIndex + 1));
            }
            else if (pattern[patternIndex] == '?')
            {
                result = valueIndex < value.Length && Match(patternIndex + 1, valueIndex + 1);
            }
            else
            {
                result = valueIndex < value.Length &&
                         char.ToUpperInvariant(pattern[patternIndex]) == char.ToUpperInvariant(value[valueIndex]) &&
                         Match(patternIndex + 1, valueIndex + 1);
            }

            memo[(patternIndex, valueIndex)] = result;
            return result;
        }
    }

    private static List<string> FindAmbiguities(
        IReadOnlyList<OverrideCandidate> overrides,
        IReadOnlyList<RuleCandidate> rules,
        string websiteName)
    {
        var diagnostics = new List<string>();
        foreach (var group in overrides.GroupBy(candidate => candidate.Specificity))
        {
            if (HasConflictingOverrides(group.Select(candidate => candidate.Configuration).ToArray()))
            {
                diagnostics.Add(
                    $"Equally specific page overrides conflict for website '{websiteName}' " +
                    $"(specificity {group.Key}).");
            }
        }

        foreach (var group in rules.GroupBy(candidate => candidate.Specificity))
        {
            if (HasConflictingRules(group.Select(candidate => candidate.Configuration).ToArray()))
            {
                diagnostics.Add(
                    $"Equally specific rules conflict for website '{websiteName}': " +
                    $"{string.Join(", ", group.Select(candidate => candidate.DisplayName).Order(StringComparer.Ordinal))}.");
            }
        }

        return diagnostics;
    }

    private static bool HasConflictingRules(IReadOnlyList<WebsiteRuleConfiguration> rules)
    {
        for (var leftIndex = 0; leftIndex < rules.Count; leftIndex++)
        {
            for (var rightIndex = leftIndex + 1; rightIndex < rules.Count; rightIndex++)
            {
                var left = rules[leftIndex];
                var right = rules[rightIndex];
                if (Conflicts(left.Profile, right.Profile) ||
                    ConflictsContent(left.ContentSelectors, left.ContentSelection, right.ContentSelectors, right.ContentSelection) ||
                ConflictsExact(left.PageTitle, right.PageTitle) ||
                Conflicts(left.BrandingPattern, right.BrandingPattern) ||
                    Conflicts(left.TitleSelectors, right.TitleSelectors) ||
                    Conflicts(left.AuthorSelectors, right.AuthorSelectors) ||
                    Conflicts(left.DateSelectors, right.DateSelectors) ||
                    Conflicts(left.PublicationSelectors, right.PublicationSelectors) ||
                    Conflicts(left.ExcludeSelectors, right.ExcludeSelectors))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasConflictingOverrides(IReadOnlyList<PageOverrideConfiguration> overrides)
    {
        for (var leftIndex = 0; leftIndex < overrides.Count; leftIndex++)
        {
            for (var rightIndex = leftIndex + 1; rightIndex < overrides.Count; rightIndex++)
            {
                var left = overrides[leftIndex];
                var right = overrides[rightIndex];
                if (ConflictsContent(left.ContentSelectors, left.ContentSelection, right.ContentSelectors, right.ContentSelection) ||
                    ConflictsExact(left.PageTitle, right.PageTitle) ||
                    Conflicts(left.BrandingPattern, right.BrandingPattern) ||
                    Conflicts(left.TitleSelectors, right.TitleSelectors) ||
                    Conflicts(left.AuthorSelectors, right.AuthorSelectors) ||
                    Conflicts(left.DateSelectors, right.DateSelectors) ||
                    Conflicts(left.PublicationSelectors, right.PublicationSelectors) ||
                    Conflicts(left.ExcludeSelectors, right.ExcludeSelectors) ||
                    (left.RequireContentMatch.HasValue &&
                     right.RequireContentMatch.HasValue &&
                     left.RequireContentMatch != right.RequireContentMatch))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool Conflicts(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left) &&
        !string.IsNullOrWhiteSpace(right) &&
        !string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static bool ConflictsExact(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left) &&
        !string.IsNullOrWhiteSpace(right) &&
        !string.Equals(left, right, StringComparison.Ordinal);

    private static bool Conflicts(IReadOnlyList<string>? left, IReadOnlyList<string>? right) =>
        left is { Count: > 0 } &&
        right is { Count: > 0 } &&
        !left.SequenceEqual(right, StringComparer.Ordinal);

    private static bool ConflictsContent(
        IReadOnlyList<string> leftSelectors,
        ContentSelectionConfiguration? leftSelection,
        IReadOnlyList<string> rightSelectors,
        ContentSelectionConfiguration? rightSelection)
    {
        var leftIsConfigured = leftSelection is not null || leftSelectors.Count > 0;
        var rightIsConfigured = rightSelection is not null || rightSelectors.Count > 0;
        if (!leftIsConfigured || !rightIsConfigured)
        {
            return false;
        }

        var leftMode = leftSelection?.Mode ?? "first-match";
        var rightMode = rightSelection?.Mode ?? "first-match";
        var leftContentSelectors = leftSelection is { Selectors.Count: > 0 }
            ? leftSelection.Selectors
            : leftSelectors;
        var rightContentSelectors = rightSelection is { Selectors.Count: > 0 }
            ? rightSelection.Selectors
            : rightSelectors;

        return !string.Equals(leftMode, rightMode, StringComparison.OrdinalIgnoreCase) ||
               !leftContentSelectors.SequenceEqual(rightContentSelectors, StringComparer.Ordinal);
    }

    private static List<ConfigurationLayer> CreateLayers(
        ExtractorConfiguration configuration,
        WebsiteConfiguration website,
        IReadOnlyList<OverrideCandidate> overrides,
        IReadOnlyList<RuleCandidate> rules)
    {
        var layers = new List<ConfigurationLayer>();
        foreach (var candidate in overrides)
        {
            layers.Add(new ConfigurationLayer(
                candidate.Configuration,
                $"website:{website.Name}.override[{candidate.Index}]"));
        }

        foreach (var candidate in rules)
        {
            layers.Add(new ConfigurationLayer(
                candidate.Configuration,
                $"website:{website.Name}.rule:{candidate.DisplayName}"));
        }

        foreach (var candidate in rules)
        {
            AddProfileLayers(configuration.Profiles, candidate.Configuration.Profile, layers);
        }

        AddProfileLayers(configuration.Profiles, website.Profile, layers);
        return layers;
    }

    private static void AddProfileLayers(
        IReadOnlyDictionary<string, ExtractionProfile> profiles,
        string? profileName,
        ICollection<ConfigurationLayer> layers)
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var currentName = profileName;
        while (!string.IsNullOrWhiteSpace(currentName))
        {
            var normalizedName = NormalizeName(currentName);
            if (!visited.Add(normalizedName))
            {
                throw new InvalidOperationException($"Circular profile inheritance detected at '{currentName}'.");
            }

            var entry = profiles.FirstOrDefault(pair =>
                string.Equals(NormalizeName(pair.Key), normalizedName, StringComparison.OrdinalIgnoreCase));
            if (entry.Key is null || entry.Value is null)
            {
                throw new InvalidOperationException($"Referenced profile '{currentName}' does not exist.");
            }

            layers.Add(new ConfigurationLayer(entry.Value, $"profile:{entry.Key}"));
            currentName = entry.Value.Extends;
        }
    }

    private static ResolvedExtractionProfile ResolveProfile(IReadOnlyList<ConfigurationLayer> layers)
    {
        return new ResolvedExtractionProfile(
            ResolveList(layers, profile => profile.ContentSelectors, rule => rule.ContentSelectors, pageOverride => pageOverride.ContentSelectors),
            ResolveContentSelection(layers),
            ResolveList(layers, profile => profile.TitleSelectors, rule => rule.TitleSelectors, pageOverride => pageOverride.TitleSelectors),
            ResolvePageTitle(layers),
            ResolveOptionalText(
                layers,
                profile => profile.BrandingPattern,
                rule => rule.BrandingPattern,
                pageOverride => pageOverride.BrandingPattern,
                "brandingPattern"),
            ResolveList(layers, profile => profile.AuthorSelectors, rule => rule.AuthorSelectors, pageOverride => pageOverride.AuthorSelectors),
            ResolveList(layers, profile => profile.DateSelectors, rule => rule.DateSelectors, pageOverride => pageOverride.DateSelectors),
            ResolveList(layers, profile => profile.PublicationSelectors, rule => rule.PublicationSelectors, pageOverride => pageOverride.PublicationSelectors),
            ResolveList(layers, profile => profile.ExcludeSelectors, rule => rule.ExcludeSelectors, pageOverride => pageOverride.ExcludeSelectors),
            ResolveRequireContentMatch(layers));
    }

    private static ResolvedValue<string?> ResolvePageTitle(IEnumerable<ConfigurationLayer> layers)
    {
        foreach (var layer in layers)
        {
            var value = layer.Configuration switch
            {
                WebsiteRuleConfiguration rule => rule.PageTitle,
                PageOverrideConfiguration pageOverride => pageOverride.PageTitle,
                _ => null
            };
            if (!string.IsNullOrWhiteSpace(value))
            {
                return new ResolvedValue<string?>(value, layer.Source);
            }
        }

        return new ResolvedValue<string?>(null, "unconfigured");
    }

    private static ResolvedValue<string?> ResolveOptionalText(
        IEnumerable<ConfigurationLayer> layers,
        Func<ExtractionProfile, string?> profileValue,
        Func<WebsiteRuleConfiguration, string?> ruleValue,
        Func<PageOverrideConfiguration, string?> overrideValue,
        string fallbackSource)
    {
        foreach (var layer in layers)
        {
            var value = layer.Configuration switch
            {
                ExtractionProfile profile => profileValue(profile),
                WebsiteRuleConfiguration rule => ruleValue(rule),
                PageOverrideConfiguration pageOverride => overrideValue(pageOverride),
                _ => null
            };
            if (!string.IsNullOrWhiteSpace(value))
            {
                return new ResolvedValue<string?>(value, layer.Source);
            }
        }

        return new ResolvedValue<string?>(null, fallbackSource);
    }

    private static ResolvedValue<bool> ResolveRequireContentMatch(IEnumerable<ConfigurationLayer> layers)
    {
        foreach (var layer in layers)
        {
            if (layer.Configuration is PageOverrideConfiguration { RequireContentMatch: { } required })
            {
                return new ResolvedValue<bool>(required, layer.Source);
            }
        }

        return new ResolvedValue<bool>(false, "default");
    }

    private static ResolvedValue<ContentSelectionConfiguration?> ResolveContentSelection(
        IEnumerable<ConfigurationLayer> layers)
    {
        foreach (var layer in layers)
        {
            var selection = layer.Configuration switch
            {
                ExtractionProfile profile => profile.ContentSelection,
                WebsiteRuleConfiguration rule => rule.ContentSelection,
                PageOverrideConfiguration pageOverride => pageOverride.ContentSelection,
                _ => throw new InvalidOperationException("Unsupported configuration layer.")
            };
            if (selection is not null)
            {
                return new ResolvedValue<ContentSelectionConfiguration?>(
                    new ContentSelectionConfiguration
                    {
                        Mode = selection.Mode,
                        Selectors = selection.Selectors.ToList()
                    },
                    layer.Source);
            }
        }

        return new ResolvedValue<ContentSelectionConfiguration?>(null, "unconfigured");
    }

    private static ResolvedValue<IReadOnlyList<string>> ResolveList(
        IEnumerable<ConfigurationLayer> layers,
        Func<ExtractionProfile, List<string>> profileValue,
        Func<WebsiteRuleConfiguration, List<string>> ruleValue,
        Func<PageOverrideConfiguration, List<string>> overrideValue)
    {
        foreach (var layer in layers)
        {
            var value = layer.Configuration switch
            {
                ExtractionProfile profile => profileValue(profile),
                WebsiteRuleConfiguration rule => ruleValue(rule),
                PageOverrideConfiguration pageOverride => overrideValue(pageOverride),
                _ => throw new InvalidOperationException("Unsupported configuration layer.")
            };
            if (value is { Count: > 0 })
            {
                return new ResolvedValue<IReadOnlyList<string>>(value.ToArray(), layer.Source);
            }
        }

        return EmptyValue("unconfigured");
    }

    private static ResolvedValue<IReadOnlyList<string>> EmptyValue(string source) =>
        new(Array.Empty<string>(), source);

    private static IReadOnlyList<string> GetContentSelectors(ResolvedExtractionProfile profile)
    {
        var configuredSelection = profile.ContentSelection.Value;
        return configuredSelection is { Selectors.Count: > 0 }
            ? configuredSelection.Selectors
            : profile.ContentSelectors.Value;
    }

    private static ContentEvaluation EvaluateContentSelectors(
        IReadOnlyList<string> selectors,
        string mode,
        IDocument? document)
    {
        var matches = selectors
            .Select(selector => (Selector: selector, Elements: document?.QuerySelectorAll(selector).ToArray() ?? Array.Empty<IElement>()))
            .ToArray();
        var matchedSelectors = matches
            .Where(match => match.Elements.Length > 0)
            .Select(match => match.Selector)
            .ToArray();

        if (string.Equals(mode, "first-match", StringComparison.OrdinalIgnoreCase))
        {
            var firstMatch = matches.FirstOrDefault(match => match.Elements.Length > 0);
            return new ContentEvaluation(matchedSelectors, firstMatch.Elements ?? Array.Empty<IElement>());
        }

        var candidates = matches.SelectMany(match => match.Elements).Distinct().ToList();
        if (string.Equals(mode, "combine", StringComparison.OrdinalIgnoreCase))
        {
            candidates = candidates
                .Where(candidate => !candidates.Any(other =>
                    !ReferenceEquals(candidate, other) && other.Contains(candidate)))
                .ToList();
        }

        return new ContentEvaluation(matchedSelectors, candidates);
    }

    private static string NormalizeName(string value)
    {
        try
        {
            return value.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            return value;
        }
    }

    private sealed record ConfigurationLayer(object Configuration, string Source);
    private sealed record ContentEvaluation(IReadOnlyList<string> MatchedSelectors, IReadOnlyList<IElement> Candidates);

    private sealed record OverrideCandidate(PageOverrideConfiguration Configuration, int Index)
    {
        public Specificity Specificity => CreateOverrideSpecificity(Configuration.Match?.Path);
    }

    private sealed record RuleCandidate(WebsiteRuleConfiguration Configuration, int Index)
    {
        public string DisplayName => Configuration.Name ?? $"rules[{Index}]";
        public Specificity Specificity => CreateRuleSpecificity(Configuration.Match);
    }

    private readonly record struct Specificity(
        int Tier,
        int LiteralCharacters,
        int LiteralSegments,
        int ConstraintCount) : IComparable<Specificity>
    {
        public int CompareTo(Specificity other)
        {
            var result = Tier.CompareTo(other.Tier);
            if (result != 0) return result;
            result = LiteralCharacters.CompareTo(other.LiteralCharacters);
            if (result != 0) return result;
            result = LiteralSegments.CompareTo(other.LiteralSegments);
            return result != 0 ? result : ConstraintCount.CompareTo(other.ConstraintCount);
        }

        public override string ToString() =>
            $"{Tier}/{LiteralCharacters}/{LiteralSegments}/{ConstraintCount}";
    }

    private static Specificity CreateOverrideSpecificity(string? path) =>
        CreateSpecificity(path, tier: 4, constraintCount: 1);

    private static Specificity CreateRuleSpecificity(RuleMatchConfiguration? match)
    {
        if (match is null)
        {
            return new Specificity(0, 0, 0, 0);
        }

        var tier = match.Paths.Count > 0 ? 3 : match.TemplateIds.Count > 0 ? 2 : 1;
        var strongestPattern = match.Paths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => CreateSpecificity(path, tier, 0))
            .OrderDescending()
            .FirstOrDefault();
        var literals = match.TemplateIds
            .Concat(match.FileNames)
            .Concat(match.SourceDirectories)
            .Concat(match.Hostnames)
            .Concat(match.Ids)
            .Concat(match.ClassTokens)
            .Concat(match.CanonicalUrls)
            .Concat(match.OriginalUrls)
            .Sum(value => value?.Count(character => character is not '*' and not '?') ?? 0);
        var constraintCount = CountConstraints(match);
        return new Specificity(
            tier,
            strongestPattern.LiteralCharacters + literals,
            strongestPattern.LiteralSegments,
            constraintCount);
    }

    private static Specificity CreateSpecificity(string? pattern, int tier, int constraintCount)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return new Specificity(tier, 0, 0, constraintCount);
        }

        var segments = pattern.Replace('\\', '/').Split('/');
        var literalCharacters = pattern.Count(character => character is not '*' and not '?');
        var literalSegments = segments.Count(segment =>
            segment.Length > 0 && !segment.Contains('*') && !segment.Contains('?'));
        return new Specificity(tier, literalCharacters, literalSegments, constraintCount);
    }

    private static int CountConstraints(RuleMatchConfiguration match) =>
        (match.SourceDirectories?.Count ?? 0) +
        (match.Hostnames?.Count ?? 0) +
        (match.Paths?.Count ?? 0) +
        (match.FileNames?.Count ?? 0) +
        (match.FileExtensions?.Count ?? 0) +
        (match.TemplateIds?.Count ?? 0) +
        (match.Selectors?.Count ?? 0) +
        (match.Ids?.Count ?? 0) +
        (match.ClassTokens?.Count ?? 0) +
        (match.Metadata?.Count ?? 0) +
        (match.CanonicalUrls?.Count ?? 0) +
        (match.OriginalUrls?.Count ?? 0);
}
