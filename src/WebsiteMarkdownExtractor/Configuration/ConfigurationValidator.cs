using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using AngleSharp.Text;

namespace WebsiteMarkdownExtractor.Configuration;

public sealed class ConfigurationValidator
{
    private static readonly HashSet<string> OutputModes =
        new(StringComparer.OrdinalIgnoreCase) { "flat-per-site", "mirrored-per-site" };
    private static readonly HashSet<string> ModifiedOutputActions =
        new(StringComparer.OrdinalIgnoreCase) { "review", "skip", "overwrite" };
    private static readonly HashSet<string> ContentSelectionModes =
        new(StringComparer.OrdinalIgnoreCase) { "first-match", "combine", "score" };
    private static readonly HashSet<string> ReservedDirectoryNames = BuildReservedDirectoryNames();

    public ConfigurationValidationResult Validate(ExtractorConfiguration configuration, string file)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(file);

        var diagnostics = new List<ConfigurationDiagnostic>();
        void Add(string section, string property, string reason) =>
            diagnostics.Add(new ConfigurationDiagnostic(file, section, property, reason));

        if (configuration.ConfigVersion is null)
        {
            Add("root", "configVersion", "A configuration version is required.");
        }
        else if (configuration.ConfigVersion != YamlConfigurationLoader.SupportedConfigVersion)
        {
            Add("root", "configVersion", $"Only version {YamlConfigurationLoader.SupportedConfigVersion} is supported.");
        }

        var defaults = configuration.Defaults;
        if (defaults is null)
        {
            Add("root", "defaults", "Defaults must not be null.");
        }
        else
        {
            ValidateEnum(defaults.OutputMode, OutputModes, "defaults", "outputMode", "output mode", Add);
            ValidateEnum(defaults.FilenameSource, Values("title"), "defaults", "filenameSource", "filename source", Add);
            ValidateEnum(defaults.RerunPolicy, Values("changed"), "defaults", "rerunPolicy", "rerun policy", Add);
            ValidateEnum(
                defaults.ModifiedOutputAction,
                ModifiedOutputActions,
                "defaults",
                "modifiedOutputAction",
                "modified-output action",
                Add);
            ValidateEnum(
                defaults.MissingSourceAction,
                Values("preserve"),
                "defaults",
                "missingSourceAction",
                "missing-source action",
                Add);
            ValidateEnum(
                defaults.CollisionStrategy,
                Values("meaningful-path"),
                "defaults",
                "collisionStrategy",
                "collision strategy",
                Add);
            ValidateEnum(
                defaults.LowConfidenceAction,
                Values("review", "skip", "extract"),
                "defaults",
                "lowConfidenceAction",
                "low-confidence action",
                Add);
            ValidateEnum(
                defaults.LanguageFilter,
                Values("preserve", "english-only"),
                "defaults",
                "languageFilter",
                "language filter",
                Add);
            ValidateEnum(
                defaults.MissingImageAction,
                Values("preserve", "placeholder", "omit"),
                "defaults",
                "missingImageAction",
                "missing-image action",
                Add);
            if (!double.IsFinite(defaults.NearDuplicateThreshold) ||
                defaults.NearDuplicateThreshold < 0 ||
                defaults.NearDuplicateThreshold > 1)
            {
                Add("defaults", "nearDuplicateThreshold",
                    "Near-duplicate threshold must be a finite number between 0 and 1.");
            }
            ValidateEnum(
                defaults.OutputQualityMode,
                Values("balanced", "strict"),
                "defaults",
                "outputQualityMode",
                "output quality mode",
                Add);
            if (defaults.MaximumConcurrency < 1 || defaults.MaximumConcurrency > 32)
            {
                Add("defaults", "maximumConcurrency",
                    "Maximum concurrency must be between 1 and 32.");
            }

            if (!defaults.PreserveEstablishedNames)
            {
                Add("defaults", "preserveEstablishedNames", "Established output names must remain stable.");
            }

            if (defaults.DeleteMissingOutputs)
            {
                Add("defaults", "deleteMissingOutputs", "Deleting missing-source outputs contradicts the non-destructive output policy.");
            }

            if (defaults.MinimumContentCharacters < 0)
            {
                Add("defaults", "minimumContentCharacters", "The minimum content character count cannot be negative.");
            }

            if (!double.IsFinite(defaults.MaximumLinkDensity) ||
                defaults.MaximumLinkDensity < 0 ||
                defaults.MaximumLinkDensity > 1)
            {
                Add("defaults", "maximumLinkDensity", "Link density must be a finite number between 0 and 1 inclusive.");
            }
        }

        ValidateEncodingFallbacks(configuration.EncodingFallbacks, Add);

        var profiles = configuration.Profiles ?? new Dictionary<string, ExtractionProfile>();
        var profileLookup = BuildProfileLookup(profiles, Add);
        ValidateProfileInheritance(profiles, profileLookup, Add);

        var selectorDocument = new HtmlParser().ParseDocument("<!doctype html><html><body></body></html>");
        foreach (var (name, profile) in profiles)
        {
            if (profile is null)
            {
                Add("profiles", name, "Profile must not be null.");
                continue;
            }

            ValidateSelectors(profile.ContentSelectors, selectorDocument, $"profiles.{name}", "contentSelectors", Add);
            ValidateSelectors(profile.TitleSelectors, selectorDocument, $"profiles.{name}", "titleSelectors", Add);
            ValidateBrandingPattern(profile.BrandingPattern, $"profiles.{name}", "brandingPattern", Add);
            ValidateSelectors(profile.AuthorSelectors, selectorDocument, $"profiles.{name}", "authorSelectors", Add);
            ValidateSelectors(profile.DateSelectors, selectorDocument, $"profiles.{name}", "dateSelectors", Add);
            ValidateSelectors(profile.PublicationSelectors, selectorDocument, $"profiles.{name}", "publicationSelectors", Add);
            ValidateSelectors(profile.ExcludeSelectors, selectorDocument, $"profiles.{name}", "excludeSelectors", Add);
            ValidateContentSelection(profile.ContentSelection, selectorDocument, $"profiles.{name}", Add);
        }

        var websites = configuration.Websites ?? new List<WebsiteConfiguration>();
        ValidateWebsites(websites, profileLookup, selectorDocument, Add);
        return new ConfigurationValidationResult(diagnostics);
    }

    private static void ValidateEncodingFallbacks(
        EncodingFallbackConfiguration? fallbacks,
        Action<string, string, string> add)
    {
        if (fallbacks is null)
        {
            add("root", "encodingFallbacks", "Encoding fallback settings must not be null.");
            return;
        }

        if (fallbacks.Global is not null)
        {
            ValidateEncodingLabel(fallbacks.Global, "encodingFallbacks", "global", add);
        }

        if (fallbacks.Websites is null)
        {
            add("encodingFallbacks", "websites", "Website encoding fallbacks must not be null.");
            return;
        }

        var websiteKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (website, encoding) in fallbacks.Websites)
        {
            if (string.IsNullOrWhiteSpace(website))
            {
                add("encodingFallbacks", "websites", "Website fallback keys must not be empty.");
                continue;
            }

            if (!websiteKeys.Add(website))
            {
                add("encodingFallbacks", $"websites.{website}", "Website fallback keys must be unique ignoring case.");
            }

            ValidateEncodingLabel(encoding, "encodingFallbacks", $"websites.{website}", add);
        }
    }

    private static void ValidateEncodingLabel(
        string? encoding,
        string section,
        string property,
        Action<string, string, string> add)
    {
        if (string.IsNullOrWhiteSpace(encoding) || !TextEncoding.IsSupported(encoding))
        {
            add(section, property, $"Encoding label '{encoding}' is empty or unsupported.");
        }
    }

    private static void ValidateWebsites(
        IReadOnlyList<WebsiteConfiguration> websites,
        IReadOnlyDictionary<string, KeyValuePair<string, ExtractionProfile>> profiles,
        IDocument selectorDocument,
        Action<string, string, string> add)
    {
        var websiteNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sourceMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var hostnameMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var outputDirectories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < websites.Count; index++)
        {
            var website = websites[index];
            var section = $"websites[{index}]";
            if (website is null)
            {
                add("websites", $"[{index}]", "Website entry must not be null.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(website.Name))
            {
                add(section, "name", "Website name is required.");
            }
            else if (!websiteNames.Add(NormalizeName(website.Name)))
            {
                add(section, "name", $"Duplicate website name '{website.Name}'.");
            }

            if (website.Match is null)
            {
                add(section, "match", "Website match settings must not be null.");
            }
            else
            {
                var matchCount = website.Match.SourceDirectories?.Count ?? 0;
                matchCount += website.Match.Hostnames?.Count ?? 0;
                if (matchCount == 0)
                {
                    add(section, "match", "At least one source directory or hostname mapping is required.");
                }

                ValidateMappings(
                    website.Match.SourceDirectories,
                    section,
                    "match.sourceDirectories",
                    sourceMappings,
                    isHostname: false,
                    add);
                ValidateMappings(
                    website.Match.Hostnames,
                    section,
                    "match.hostnames",
                    hostnameMappings,
                    isHostname: true,
                    add);
            }

            var outputDirectory = website.Output?.DirectoryName ?? website.Name;
            if (ValidateOutputDirectoryName(outputDirectory) is { } outputError)
            {
                add(section, "output.directoryName", outputError);
            }
            else if (outputDirectory is not null)
            {
                var key = NormalizeName(outputDirectory);
                if (outputDirectories.TryGetValue(key, out var previousWebsite))
                {
                    add(
                        section,
                        "output.directoryName",
                        $"Output directory '{outputDirectory}' collides with website '{previousWebsite}'.");
                }
                else
                {
                    outputDirectories.Add(key, website.Name ?? $"websites[{index}]");
                }
            }

            if (website.Output is not null)
            {
                ValidateOptionalOutputMode(website.Output.Mode, section, "output.mode", add);
            }

            ValidateProfileReference(website.Profile, section, "profile", profiles, add);

            var ruleNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rules = website.Rules ?? new List<WebsiteRuleConfiguration>();
            for (var ruleIndex = 0; ruleIndex < rules.Count; ruleIndex++)
            {
                var rule = rules[ruleIndex];
                var ruleSection = $"{section}.rules[{ruleIndex}]";
                if (rule is null)
                {
                    add(section, $"rules[{ruleIndex}]", "Rule must not be null.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(rule.Name))
                {
                    add(ruleSection, "name", "Rule name is required.");
                }
                else if (!ruleNames.Add(NormalizeName(rule.Name)))
                {
                    add(ruleSection, "name", $"Duplicate rule name '{rule.Name}' within website '{website.Name}'.");
                }

                ValidateProfileReference(rule.Profile, ruleSection, "profile", profiles, add);
                ValidateRuleMatch(rule.Match, ruleSection, selectorDocument, add);
                ValidateSelectors(rule.ContentSelectors, selectorDocument, ruleSection, "contentSelectors", add);
                ValidateSelectors(rule.TitleSelectors, selectorDocument, ruleSection, "titleSelectors", add);
                ValidateOptionalPageTitle(rule.PageTitle, ruleSection, "pageTitle", add);
                ValidateBrandingPattern(rule.BrandingPattern, ruleSection, "brandingPattern", add);
                ValidateSelectors(rule.AuthorSelectors, selectorDocument, ruleSection, "authorSelectors", add);
                ValidateSelectors(rule.DateSelectors, selectorDocument, ruleSection, "dateSelectors", add);
                ValidateSelectors(rule.PublicationSelectors, selectorDocument, ruleSection, "publicationSelectors", add);
                ValidateSelectors(rule.ExcludeSelectors, selectorDocument, ruleSection, "excludeSelectors", add);
                ValidateContentSelection(rule.ContentSelection, selectorDocument, ruleSection, add);
            }

            var overrides = website.Overrides ?? new List<PageOverrideConfiguration>();
            for (var overrideIndex = 0; overrideIndex < overrides.Count; overrideIndex++)
            {
                var pageOverride = overrides[overrideIndex];
                var overrideSection = $"{section}.overrides[{overrideIndex}]";
                if (pageOverride is null)
                {
                    add(section, $"overrides[{overrideIndex}]", "Page override must not be null.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(pageOverride.Match?.Path))
                {
                    add(overrideSection, "match.path", "Override path is required.");
                }
                else
                {
                    ValidatePathPattern(pageOverride.Match.Path, overrideSection, "match.path", add);
                }

                ValidateSelectors(pageOverride.ContentSelectors, selectorDocument, overrideSection, "contentSelectors", add);
                ValidateSelectors(pageOverride.TitleSelectors, selectorDocument, overrideSection, "titleSelectors", add);
                ValidateOptionalPageTitle(pageOverride.PageTitle, overrideSection, "pageTitle", add);
                ValidateBrandingPattern(pageOverride.BrandingPattern, overrideSection, "brandingPattern", add);
                ValidateSelectors(pageOverride.AuthorSelectors, selectorDocument, overrideSection, "authorSelectors", add);
                ValidateSelectors(pageOverride.DateSelectors, selectorDocument, overrideSection, "dateSelectors", add);
                ValidateSelectors(pageOverride.PublicationSelectors, selectorDocument, overrideSection, "publicationSelectors", add);
                ValidateSelectors(pageOverride.ExcludeSelectors, selectorDocument, overrideSection, "excludeSelectors", add);
                ValidateContentSelection(pageOverride.ContentSelection, selectorDocument, overrideSection, add);

                if (pageOverride.RequireContentMatch == true &&
                    !HasSelectors(pageOverride.ContentSelectors) &&
                    !HasSelectors(pageOverride.ContentSelection?.Selectors) &&
                    !WebsiteHasAnyContentSelector(website, profiles))
                {
                    add(
                        overrideSection,
                        "requireContentMatch",
                        "A required content match needs at least one configured content selector.");
                }
            }
        }
    }

    private static bool WebsiteHasAnyContentSelector(
        WebsiteConfiguration website,
        IReadOnlyDictionary<string, KeyValuePair<string, ExtractionProfile>> profiles)
    {
        if (ProfileHasContentSelector(website.Profile, profiles, new HashSet<string>(StringComparer.OrdinalIgnoreCase)))
        {
            return true;
        }

        return website.Rules?.Any(rule =>
            rule is not null &&
            (HasSelectors(rule.ContentSelectors) ||
             HasSelectors(rule.ContentSelection?.Selectors) ||
             ProfileHasContentSelector(
                 rule.Profile,
                 profiles,
                 new HashSet<string>(StringComparer.OrdinalIgnoreCase)))) == true;
    }

    private static bool ProfileHasContentSelector(
        string? profileName,
        IReadOnlyDictionary<string, KeyValuePair<string, ExtractionProfile>> profiles,
        HashSet<string> visited)
    {
        if (string.IsNullOrWhiteSpace(profileName))
        {
            return false;
        }

        var key = NormalizeName(profileName);
        if (!visited.Add(key) || !profiles.TryGetValue(key, out var entry))
        {
            return false;
        }

        return HasSelectors(entry.Value.ContentSelectors) ||
               HasSelectors(entry.Value.ContentSelection?.Selectors) ||
               ProfileHasContentSelector(entry.Value.Extends, profiles, visited);
    }

    private static void ValidateRuleMatch(
        RuleMatchConfiguration? match,
        string section,
        IDocument selectorDocument,
        Action<string, string, string> add)
    {
        if (match is null)
        {
            add(section, "match", "Rule match settings must not be null.");
            return;
        }

        var count = (match.SourceDirectories?.Count ?? 0) +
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
        if (count == 0)
        {
            add(section, "match", "A rule must specify at least one matching dimension.");
        }

        ValidatePathMappings(match.SourceDirectories, section, "match.sourceDirectories", add);
        ValidateHostnames(match.Hostnames, section, "match.hostnames", add);
        if (match.Paths is not null)
        {
            for (var index = 0; index < match.Paths.Count; index++)
            {
                ValidatePathPattern(match.Paths[index], section, $"match.paths[{index}]", add);
            }
        }

        ValidateFileNames(match.FileNames, section, "match.fileNames", add);
        ValidateFileExtensions(match.FileExtensions, section, "match.fileExtensions", add);
        ValidateNonEmptyValues(match.TemplateIds, section, "match.templateIds", add);
        ValidateSelectors(match.Selectors, selectorDocument, section, "match.selectors", add);
        ValidateNonEmptyValues(match.Ids, section, "match.ids", add);
        ValidateClassTokens(match.ClassTokens, section, "match.classTokens", add);
        ValidateMetadata(match.Metadata, section, "match.metadata", add);
        ValidateAbsoluteUrls(match.CanonicalUrls, section, "match.canonicalUrls", add);
        ValidateAbsoluteUrls(match.OriginalUrls, section, "match.originalUrls", add);
    }

    private static void ValidatePathMappings(
        IReadOnlyList<string>? values,
        string section,
        string property,
        Action<string, string, string> add)
    {
        if (values is null)
        {
            add(section, property, "Mapping list must not be null.");
            return;
        }

        for (var index = 0; index < values.Count; index++)
        {
            if (ValidateRelativePath(values[index], allowWildcards: false) is { } error)
            {
                add(section, $"{property}[{index}]", error);
            }
        }
    }

    private static void ValidateHostnames(
        IReadOnlyList<string>? values,
        string section,
        string property,
        Action<string, string, string> add)
    {
        if (values is null)
        {
            add(section, property, "Hostname list must not be null.");
            return;
        }

        for (var index = 0; index < values.Count; index++)
        {
            var hostname = values[index]?.Trim().TrimEnd('.');
            if (string.IsNullOrWhiteSpace(hostname) ||
                hostname.Contains('/') ||
                hostname.Contains('\\') ||
                Uri.CheckHostName(hostname) == UriHostNameType.Unknown)
            {
                add(section, $"{property}[{index}]", $"Invalid hostname '{values[index]}'.");
            }
        }
    }

    private static void ValidateFileNames(
        IReadOnlyList<string>? values,
        string section,
        string property,
        Action<string, string, string> add)
    {
        ValidateNonEmptyValues(values, section, property, add);
        if (values is null)
        {
            return;
        }

        for (var index = 0; index < values.Count; index++)
        {
            if (!string.IsNullOrWhiteSpace(values[index]) &&
                (values[index].Contains('/') || values[index].Contains('\\') ||
                 values[index].Contains('*') || values[index].Contains('?')))
            {
                add(section, $"{property}[{index}]", "A filename match must be literal and must not contain path separators or glob characters.");
            }
        }
    }

    private static void ValidateFileExtensions(
        IReadOnlyList<string>? values,
        string section,
        string property,
        Action<string, string, string> add)
    {
        ValidateNonEmptyValues(values, section, property, add);
        if (values is null)
        {
            return;
        }

        for (var index = 0; index < values.Count; index++)
        {
            if (!string.IsNullOrWhiteSpace(values[index]) &&
                (values[index].Contains('/') || values[index].Contains('\\') ||
                 values[index].Contains('*') || values[index].Contains('?')))
            {
                add(section, $"{property}[{index}]", "A file extension must be a literal extension without path or glob characters.");
            }
        }
    }

    private static void ValidateNonEmptyValues(
        IReadOnlyList<string>? values,
        string section,
        string property,
        Action<string, string, string> add)
    {
        if (values is null)
        {
            add(section, property, "Match list must not be null.");
            return;
        }

        for (var index = 0; index < values.Count; index++)
        {
            if (string.IsNullOrWhiteSpace(values[index]))
            {
                add(section, $"{property}[{index}]", "Match value must not be empty.");
            }
        }
    }

    private static void ValidateClassTokens(
        IReadOnlyList<string>? values,
        string section,
        string property,
        Action<string, string, string> add)
    {
        ValidateNonEmptyValues(values, section, property, add);
        if (values is null)
        {
            return;
        }

        for (var index = 0; index < values.Count; index++)
        {
            if (!string.IsNullOrWhiteSpace(values[index]) && values[index].Any(char.IsWhiteSpace))
            {
                add(section, $"{property}[{index}]", "A class-token match must contain one token.");
            }
        }
    }

    private static void ValidateMetadata(
        IReadOnlyDictionary<string, string>? metadata,
        string section,
        string property,
        Action<string, string, string> add)
    {
        if (metadata is null)
        {
            add(section, property, "Metadata match must not be null.");
            return;
        }

        foreach (var (key, value) in metadata)
        {
            if (string.IsNullOrWhiteSpace(key) || value is null)
            {
                add(section, property, "Metadata matches require a non-empty key and a value.");
            }
        }
    }

    private static void ValidateAbsoluteUrls(
        IReadOnlyList<string>? values,
        string section,
        string property,
        Action<string, string, string> add)
    {
        ValidateNonEmptyValues(values, section, property, add);
        if (values is null)
        {
            return;
        }

        for (var index = 0; index < values.Count; index++)
        {
            if (!Uri.TryCreate(values[index], UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                add(section, $"{property}[{index}]", "URL match must be an absolute HTTP or HTTPS URL.");
            }
        }
    }

    private static void ValidateMappings(
        IReadOnlyList<string>? mappings,
        string section,
        string property,
        IDictionary<string, string> knownMappings,
        bool isHostname,
        Action<string, string, string> add)
    {
        if (mappings is null)
        {
            add(section, property, "Mapping list must not be null.");
            return;
        }

        for (var index = 0; index < mappings.Count; index++)
        {
            var value = mappings[index];
            var itemProperty = $"{property}[{index}]";
            if (string.IsNullOrWhiteSpace(value))
            {
                add(section, itemProperty, "Mapping value must not be empty.");
                continue;
            }

            string key;
            if (isHostname)
            {
                key = value.Trim().TrimEnd('.').ToUpperInvariant();
                if (key.Length == 0 || key.Contains('/') || key.Contains('\\'))
                {
                    add(section, itemProperty, "Hostname mapping must be a hostname, not a path.");
                    continue;
                }
            }
            else
            {
                if (ValidateRelativePath(value, allowWildcards: false) is { } pathError)
                {
                    add(section, itemProperty, pathError);
                    continue;
                }

                key = NormalizePath(value);
            }

            if (knownMappings.TryGetValue(key, out var previousWebsite))
            {
                add(section, itemProperty, $"Mapping '{value}' duplicates a mapping for website '{previousWebsite}'.");
            }
            else
            {
                knownMappings.Add(key, section);
            }
        }
    }

    private static Dictionary<string, KeyValuePair<string, ExtractionProfile>> BuildProfileLookup(
        IDictionary<string, ExtractionProfile> profiles,
        Action<string, string, string> add)
    {
        var lookup = new Dictionary<string, KeyValuePair<string, ExtractionProfile>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in profiles)
        {
            if (string.IsNullOrWhiteSpace(entry.Key))
            {
                add("profiles", "name", "Profile name must not be empty.");
                continue;
            }

            var normalizedName = NormalizeName(entry.Key);
            if (!lookup.TryAdd(normalizedName, entry))
            {
                add("profiles", entry.Key, $"Duplicate profile name '{entry.Key}' ignoring case and Unicode normalization.");
            }
        }

        return lookup;
    }

    private static void ValidateProfileInheritance(
        IDictionary<string, ExtractionProfile> profiles,
        IReadOnlyDictionary<string, KeyValuePair<string, ExtractionProfile>> profileLookup,
        Action<string, string, string> add)
    {
        var states = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var stack = new List<string>();
        var reportedCycles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in profiles.Keys)
        {
            Visit(name);
        }

        void Visit(string name)
        {
            var key = NormalizeName(name);
            if (!profileLookup.TryGetValue(key, out var entry) || entry.Value is null)
            {
                return;
            }

            if (states.TryGetValue(key, out var state))
            {
                if (state == 2)
                {
                    return;
                }

                if (state == 1)
                {
                    var cycleStart = stack.FindIndex(item => string.Equals(item, key, StringComparison.OrdinalIgnoreCase));
                    var cycle = string.Join(" -> ", stack.Skip(Math.Max(cycleStart, 0)).Append(key));
                    if (reportedCycles.Add(cycle))
                    {
                        add("profiles", $"{entry.Key}.extends", $"Circular profile inheritance detected: {cycle}.");
                    }

                    return;
                }
            }

            states[key] = 1;
            stack.Add(key);
            var parentName = entry.Value.Extends;
            if (!string.IsNullOrWhiteSpace(parentName))
            {
                var parentKey = NormalizeName(parentName);
                if (!profileLookup.ContainsKey(parentKey))
                {
                    add("profiles", $"{entry.Key}.extends", $"Referenced profile '{parentName}' does not exist.");
                }
                else
                {
                    Visit(parentName);
                }
            }

            stack.RemoveAt(stack.Count - 1);
            states[key] = 2;
        }
    }

    private static void ValidateProfileReference(
        string? profileName,
        string section,
        string property,
        IReadOnlyDictionary<string, KeyValuePair<string, ExtractionProfile>> profiles,
        Action<string, string, string> add)
    {
        if (!string.IsNullOrWhiteSpace(profileName) && !profiles.ContainsKey(NormalizeName(profileName)))
        {
            add(section, property, $"Referenced profile '{profileName}' does not exist.");
        }
    }

    private static void ValidateContentSelection(
        ContentSelectionConfiguration? selection,
        IDocument selectorDocument,
        string section,
        Action<string, string, string> add)
    {
        if (selection is null)
        {
            return;
        }

        ValidateEnum(
            selection.Mode,
            ContentSelectionModes,
            section,
            "contentSelection.mode",
            "content selection mode",
            add);
        ValidateSelectors(selection.Selectors, selectorDocument, section, "contentSelection.selectors", add);
        if (string.Equals(selection.Mode, "combine", StringComparison.OrdinalIgnoreCase) &&
            !HasSelectors(selection.Selectors))
        {
            add(section, "contentSelection.selectors", "Combine mode requires at least one selector.");
        }
    }

    private static void ValidateSelectors(
        IReadOnlyList<string>? selectors,
        IDocument document,
        string section,
        string property,
        Action<string, string, string> add)
    {
        if (selectors is null)
        {
            add(section, property, "Selector list must not be null.");
            return;
        }

        for (var index = 0; index < selectors.Count; index++)
        {
            var selector = selectors[index];
            var itemProperty = $"{property}[{index}]";
            if (string.IsNullOrWhiteSpace(selector))
            {
                add(section, itemProperty, "Selector must not be empty.");
                continue;
            }

            try
            {
                document.QuerySelector(selector);
            }
            catch (Exception exception) when (exception is DomException or ArgumentException)
            {
                add(section, itemProperty, $"Invalid CSS selector '{selector}': {exception.Message}");
            }
        }
    }

    private static void ValidateOptionalPageTitle(
        string? value,
        string section,
        string property,
        Action<string, string, string> add)
    {
        if (value is not null && string.IsNullOrWhiteSpace(value))
        {
            add(section, property, "A configured page title must not be empty.");
        }
    }

    private static void ValidateBrandingPattern(
        string? value,
        string section,
        string property,
        Action<string, string, string> add)
    {
        if (value is not null &&
            (string.IsNullOrWhiteSpace(value) || !value.Any(char.IsLetterOrDigit)))
        {
            add(section, property, "Branding pattern must contain a non-whitespace letter or digit.");
        }
    }

    private static void ValidatePathPattern(
        string? pattern,
        string section,
        string property,
        Action<string, string, string> add)
    {
        if (ValidateRelativePath(pattern, allowWildcards: true) is { } error)
        {
            add(section, property, error);
        }
    }

    private static string? ValidateRelativePath(string? value, bool allowWildcards)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "Relative path or pattern must not be empty.";
        }

        if (value.Contains('\0'))
        {
            return "Path or pattern contains a NUL character.";
        }

        var normalized = value.Replace('\\', '/');
        if (normalized.StartsWith('/') ||
            Path.IsPathRooted(value) ||
            Regex.IsMatch(normalized, @"^[A-Za-z]:"))
        {
            return "Path or pattern must be relative.";
        }

        var segments = normalized.Split('/');
        if (segments.Any(segment => segment is ".." or "."))
        {
            return "Path or pattern must not contain '.' or '..' segments.";
        }

        if (segments.Any(string.IsNullOrWhiteSpace))
        {
            return "Path or pattern must not contain empty path segments.";
        }

        if (!allowWildcards && normalized.IndexOfAny(new[] { '*', '?' }) >= 0)
        {
            return "Source directory mappings must not contain wildcard characters.";
        }

        if (allowWildcards && (normalized.Contains('[') || normalized.Contains(']')))
        {
            return "Character-class glob patterns are not supported; use '*', '**', or '?'.";
        }

        if (allowWildcards && segments.Any(segment =>
                segment.Contains("**", StringComparison.Ordinal) && segment != "**"))
        {
            return "'**' must be a complete path segment; use '*' or '?' within a segment.";
        }

        if (normalized.Contains(':'))
        {
            return "Path or pattern must not contain a colon.";
        }

        return null;
    }

    internal static string? ValidateOutputDirectoryName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "A safe output directory name is required.";
        }

        if (name is "." or ".." ||
            Path.IsPathRooted(name) ||
            Regex.IsMatch(name, @"^[A-Za-z]:") ||
            name.Contains('/') ||
            name.Contains('\\'))
        {
            return "Output directory name must be one relative path segment.";
        }

        if (name.Any(character =>
                char.IsControl(character) || "<>:\"|?*".Contains(character)))
        {
            return "Output directory name contains a character that is unsafe on Windows.";
        }

        if (name.EndsWith('.') || name.EndsWith(' '))
        {
            return "Output directory name must not end with a dot or space.";
        }

        var deviceName = name.Split('.')[0].TrimEnd(' ');
        if (ReservedDirectoryNames.Contains(deviceName))
        {
            return $"Output directory name '{name}' is a reserved Windows device name.";
        }

        return null;
    }

    private static void ValidateOptionalOutputMode(
        string? mode,
        string section,
        string property,
        Action<string, string, string> add)
    {
        if (mode is not null)
        {
            ValidateEnum(mode, OutputModes, section, property, "output mode", add);
        }
    }

    private static void ValidateEnum(
        string? value,
        IReadOnlySet<string> allowedValues,
        string section,
        string property,
        string displayName,
        Action<string, string, string> add)
    {
        if (string.IsNullOrWhiteSpace(value) || !allowedValues.Contains(value))
        {
            add(section, property, $"Invalid {displayName} '{value}'. Allowed values: {string.Join(", ", allowedValues.Order())}.");
        }
    }

    private static IReadOnlySet<string> Values(params string[] values) =>
        new HashSet<string>(values, StringComparer.OrdinalIgnoreCase);

    private static bool HasSelectors(IEnumerable<string>? selectors) =>
        selectors?.Any(selector => !string.IsNullOrWhiteSpace(selector)) == true;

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

    private static string NormalizePath(string value) =>
        NormalizeName(value.Replace('\\', '/').TrimEnd('/')).ToUpperInvariant();

    private static HashSet<string> BuildReservedDirectoryNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL"
        };
        for (var index = 1; index <= 9; index++)
        {
            names.Add($"COM{index}");
            names.Add($"LPT{index}");
        }

        return names;
    }
}
