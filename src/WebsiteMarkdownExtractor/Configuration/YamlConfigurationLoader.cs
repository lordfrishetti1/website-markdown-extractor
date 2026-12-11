using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace WebsiteMarkdownExtractor.Configuration;

public sealed class YamlConfigurationLoader
{
    public const int SupportedConfigVersion = 1;

    private readonly IDeserializer _deserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .WithDuplicateKeyChecking()
        .Build();

    public ExtractorConfiguration Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            using var reader = File.OpenText(path);
            return Load(reader, path);
        }
        catch (ConfigurationLoadException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new ConfigurationLoadException(
                path,
                "file",
                "path",
                $"Could not read configuration '{path}': {exception.Message}",
                exception);
        }
    }

    public ExtractorConfiguration LoadFromText(string yaml, string sourceName = "<memory>")
    {
        ArgumentNullException.ThrowIfNull(yaml);

        using var reader = new StringReader(yaml);
        return Load(reader, sourceName);
    }

    private ExtractorConfiguration Load(TextReader reader, string sourceName)
    {
        ExtractorConfiguration? configuration;
        try
        {
            configuration = _deserializer.Deserialize<ExtractorConfiguration>(reader);
        }
        catch (YamlException exception)
        {
            throw new ConfigurationLoadException(
                sourceName,
                "document",
                "syntax",
                $"Invalid YAML configuration '{sourceName}': {exception.Message}",
                exception);
        }

        if (configuration is null)
        {
            throw new ConfigurationLoadException(
                sourceName,
                "document",
                "root",
                $"Configuration '{sourceName}' must contain a YAML mapping.");
        }

        if (configuration.ConfigVersion is null)
        {
            throw new ConfigurationLoadException(
                sourceName,
                "root",
                "configVersion",
                $"Required property 'configVersion' is missing from '{sourceName}'.");
        }

        if (configuration.ConfigVersion.Value != SupportedConfigVersion)
        {
            throw new ConfigurationLoadException(
                sourceName,
                "root",
                "configVersion",
                $"Unsupported configVersion '{configuration.ConfigVersion}' in '{sourceName}'. " +
                $"Only version {SupportedConfigVersion} is supported.");
        }

        EnsureModelMembersAreNotNull(configuration, sourceName);
        return configuration;
    }

    private static void EnsureModelMembersAreNotNull(ExtractorConfiguration configuration, string sourceName)
    {
        Require(configuration.Defaults, "defaults", sourceName);
        Require(configuration.Profiles, "profiles", sourceName);
        Require(configuration.Websites, "websites", sourceName);
        Require(configuration.CollectionSettings, "collectionSettings", sourceName);
        Require(configuration.ErrorPagePatterns, "errorPagePatterns", sourceName);
        Require(configuration.JunkPatterns, "junkPatterns", sourceName);
        Require(configuration.EncodingFallbacks, "encodingFallbacks", sourceName);
        Require(configuration.EncodingFallbacks.Websites, "encodingFallbacks.websites", sourceName);

        foreach (var (name, profile) in configuration.Profiles)
        {
            Require(profile, $"profiles.{name}", sourceName);
            Require(profile.ContentSelectors, $"profiles.{name}.contentSelectors", sourceName);
            Require(profile.TitleSelectors, $"profiles.{name}.titleSelectors", sourceName);
            Require(profile.AuthorSelectors, $"profiles.{name}.authorSelectors", sourceName);
            Require(profile.DateSelectors, $"profiles.{name}.dateSelectors", sourceName);
            Require(profile.PublicationSelectors, $"profiles.{name}.publicationSelectors", sourceName);
            Require(profile.ExcludeSelectors, $"profiles.{name}.excludeSelectors", sourceName);
            if (profile.ContentSelection is not null)
            {
                Require(profile.ContentSelection.Selectors, $"profiles.{name}.contentSelection.selectors", sourceName);
            }
        }

        for (var websiteIndex = 0; websiteIndex < configuration.Websites.Count; websiteIndex++)
        {
            var website = configuration.Websites[websiteIndex];
            var websitePath = $"websites[{websiteIndex}]";
            Require(website, websitePath, sourceName);
            Require(website.Match, $"{websitePath}.match", sourceName);
            Require(website.Match.SourceDirectories, $"{websitePath}.match.sourceDirectories", sourceName);
            Require(website.Match.Hostnames, $"{websitePath}.match.hostnames", sourceName);
            Require(website.Output, $"{websitePath}.output", sourceName);
            Require(website.Rules, $"{websitePath}.rules", sourceName);
            Require(website.Overrides, $"{websitePath}.overrides", sourceName);

            for (var ruleIndex = 0; ruleIndex < website.Rules.Count; ruleIndex++)
            {
                var rule = website.Rules[ruleIndex];
                var rulePath = $"{websitePath}.rules[{ruleIndex}]";
                Require(rule, rulePath, sourceName);
                Require(rule.Match, $"{rulePath}.match", sourceName);
                Require(rule.Match.SourceDirectories, $"{rulePath}.match.sourceDirectories", sourceName);
                Require(rule.Match.Hostnames, $"{rulePath}.match.hostnames", sourceName);
                Require(rule.Match.Paths, $"{rulePath}.match.paths", sourceName);
                Require(rule.Match.FileNames, $"{rulePath}.match.fileNames", sourceName);
                Require(rule.Match.FileExtensions, $"{rulePath}.match.fileExtensions", sourceName);
                Require(rule.Match.TemplateIds, $"{rulePath}.match.templateIds", sourceName);
                Require(rule.Match.Selectors, $"{rulePath}.match.selectors", sourceName);
                Require(rule.Match.Ids, $"{rulePath}.match.ids", sourceName);
                Require(rule.Match.ClassTokens, $"{rulePath}.match.classTokens", sourceName);
                Require(rule.Match.Metadata, $"{rulePath}.match.metadata", sourceName);
                Require(rule.Match.CanonicalUrls, $"{rulePath}.match.canonicalUrls", sourceName);
                Require(rule.Match.OriginalUrls, $"{rulePath}.match.originalUrls", sourceName);
                Require(rule.ContentSelectors, $"{rulePath}.contentSelectors", sourceName);
                Require(rule.TitleSelectors, $"{rulePath}.titleSelectors", sourceName);
                Require(rule.AuthorSelectors, $"{rulePath}.authorSelectors", sourceName);
                Require(rule.DateSelectors, $"{rulePath}.dateSelectors", sourceName);
                Require(rule.PublicationSelectors, $"{rulePath}.publicationSelectors", sourceName);
                Require(rule.ExcludeSelectors, $"{rulePath}.excludeSelectors", sourceName);
                if (rule.ContentSelection is not null)
                {
                    Require(rule.ContentSelection.Selectors, $"{rulePath}.contentSelection.selectors", sourceName);
                }
            }

            for (var overrideIndex = 0; overrideIndex < website.Overrides.Count; overrideIndex++)
            {
                var pageOverride = website.Overrides[overrideIndex];
                var overridePath = $"{websitePath}.overrides[{overrideIndex}]";
                Require(pageOverride, overridePath, sourceName);
                Require(pageOverride.Match, $"{overridePath}.match", sourceName);
                Require(pageOverride.ContentSelectors, $"{overridePath}.contentSelectors", sourceName);
                Require(pageOverride.TitleSelectors, $"{overridePath}.titleSelectors", sourceName);
                Require(pageOverride.AuthorSelectors, $"{overridePath}.authorSelectors", sourceName);
                Require(pageOverride.DateSelectors, $"{overridePath}.dateSelectors", sourceName);
                Require(pageOverride.PublicationSelectors, $"{overridePath}.publicationSelectors", sourceName);
                Require(pageOverride.ExcludeSelectors, $"{overridePath}.excludeSelectors", sourceName);
                if (pageOverride.ContentSelection is not null)
                {
                    Require(
                        pageOverride.ContentSelection.Selectors,
                        $"{overridePath}.contentSelection.selectors",
                        sourceName);
                }
            }
        }
    }

    private static void Require(object? value, string propertyPath, string sourceName)
    {
        if (value is null)
        {
            var separator = propertyPath.IndexOf('.');
            var section = separator < 0 ? "root" : propertyPath[..separator];
            var property = separator < 0 ? propertyPath : propertyPath[(separator + 1)..];
            throw new ConfigurationLoadException(
                sourceName,
                section,
                property,
                $"Configuration '{sourceName}' contains null for '{propertyPath}'.");
        }
    }
}
