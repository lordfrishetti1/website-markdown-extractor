using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Tests.Configuration;

public sealed class YamlConfigurationLoaderTests
{
    private readonly YamlConfigurationLoader _loader = new();

    [Fact]
    public void LoadsVersionOneConfigurationAndMapsNestedSettings()
    {
        var configuration = _loader.LoadFromText(ValidConfiguration, "synthetic.yaml");

        Assert.Equal(1, configuration.ConfigVersion);
        Assert.Equal("mirrored-per-site", configuration.Defaults.OutputMode);
        Assert.Equal(0.42, configuration.Defaults.MaximumLinkDensity);
        Assert.Equal("historical-base", configuration.Profiles["historical-article"].Extends);
        Assert.Equal(new[] { ".article-body" }, configuration.Profiles["historical-article"].ContentSelectors);
        Assert.Equal(new[] { "publications" }, configuration.Profiles["historical-article"].PublicationSelectors);
        Assert.Equal("Historical Archive", configuration.Profiles["historical-base"].BrandingPattern);
        Assert.Equal("synthetic collection", configuration.CollectionSettings["name"]);
        Assert.Equal(new[] { "not-found" }, configuration.ErrorPagePatterns);
        Assert.Equal(new[] { ".cookie-banner" }, configuration.JunkPatterns);
        Assert.Equal("windows-1252", configuration.EncodingFallbacks.Global);
        Assert.Equal("iso-8859-1", configuration.EncodingFallbacks.Websites["church.org"]);

        var website = Assert.Single(configuration.Websites);
        Assert.Equal("church.org", website.Name);
        Assert.Equal(new[] { "church.org" }, website.Match.SourceDirectories);
        Assert.Equal(new[] { "www.church.org" }, website.Match.Hostnames);
        Assert.Equal("church.org", website.Output.DirectoryName);
        Assert.Equal("article-main", website.Profile);

        var rule = Assert.Single(website.Rules);
        Assert.Equal("Articles", rule.Name);
        Assert.Equal(new[] { "articles/**" }, rule.Match.Paths);
        Assert.Equal(new[] { "article-template" }, rule.Match.TemplateIds);
        Assert.Equal(new[] { "#article-body", ".article-content" }, rule.ContentSelectors);
        Assert.Equal("A Specific Article", rule.PageTitle);
        Assert.Equal("Historical Archive", rule.BrandingPattern);

        var pageOverride = Assert.Single(website.Overrides);
        Assert.Equal("articles/1998/special.html", pageOverride.Match.Path);
        Assert.Equal("Special Historical Article", pageOverride.PageTitle);
        Assert.Equal("Church Archive", pageOverride.BrandingPattern);
        Assert.True(pageOverride.RequireContentMatch);
        Assert.Equal("combine", pageOverride.ContentSelection?.Mode);
        Assert.Equal(new[] { "#special-heading", "#special-body" }, pageOverride.ContentSelection?.Selectors);
    }

    [Fact]
    public void LoadsConfigurationFromAFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"WebsiteMarkdownExtractor.ConfigTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);

        try
        {
            var path = Path.Combine(directory, "extractor.yaml");
            File.WriteAllText(path, "configVersion: 1");

            Assert.Equal(1, _loader.Load(path).ConfigVersion);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void AppliesDocumentedDefaultsWhenDefaultsAreOmitted()
    {
        var configuration = _loader.LoadFromText("configVersion: 1");

        Assert.Equal("flat-per-site", configuration.Defaults.OutputMode);
        Assert.Equal("title", configuration.Defaults.FilenameSource);
        Assert.Equal("changed", configuration.Defaults.RerunPolicy);
        Assert.Equal("review", configuration.Defaults.ModifiedOutputAction);
        Assert.Equal("preserve", configuration.Defaults.MissingSourceAction);
        Assert.True(configuration.Defaults.PreserveEstablishedNames);
        Assert.False(configuration.Defaults.DeleteMissingOutputs);
        Assert.Equal("meaningful-path", configuration.Defaults.CollisionStrategy);
        Assert.True(configuration.Defaults.StableSuffixFallback);
        Assert.True(configuration.Defaults.PreserveLinks);
        Assert.True(configuration.Defaults.PreserveImages);
        Assert.True(configuration.Defaults.PreserveTables);
        Assert.Equal("review", configuration.Defaults.LowConfidenceAction);
        Assert.Equal(200, configuration.Defaults.MinimumContentCharacters);
        Assert.Equal(0.60, configuration.Defaults.MaximumLinkDensity);
    }

    [Fact]
    public void RejectsMalformedYamlAndPreservesSourceContext()
    {
        var exception = Assert.Throws<ConfigurationLoadException>(() =>
            _loader.LoadFromText("configVersion: [", "broken.yaml"));

        Assert.Equal("broken.yaml", exception.SourceName);
        Assert.Contains("Invalid YAML", exception.Message);
        Assert.NotNull(exception.InnerException);
    }

    [Fact]
    public void RejectsAMissingConfigVersion()
    {
        var exception = Assert.Throws<ConfigurationLoadException>(() =>
            _loader.LoadFromText("defaults: {}", "missing-version.yaml"));

        Assert.Contains("configVersion", exception.Message);
    }

    [Fact]
    public void RejectsUnsupportedConfigVersionsWithoutReinterpretingThem()
    {
        var exception = Assert.Throws<ConfigurationLoadException>(() =>
            _loader.LoadFromText("configVersion: 2", "future-version.yaml"));

        Assert.Contains("Unsupported configVersion '2'", exception.Message);
        Assert.Contains("Only version 1 is supported", exception.Message);
    }

    [Fact]
    public void TreatsZeroAsAnUnsupportedVersionRatherThanAsAMissingVersion()
    {
        var exception = Assert.Throws<ConfigurationLoadException>(() =>
            _loader.LoadFromText("configVersion: 0", "zero-version.yaml"));

        Assert.Contains("Unsupported configVersion '0'", exception.Message);
    }

    [Fact]
    public void RejectsDuplicateYamlKeys()
    {
        const string yaml = """
            configVersion: 1
            configVersion: 1
            """;

        Assert.Throws<ConfigurationLoadException>(() =>
            _loader.LoadFromText(yaml, "duplicate-key.yaml"));
    }

    [Fact]
    public void RejectsUnknownPropertiesInsteadOfSilentlyIgnoringThem()
    {
        const string yaml = """
            configVersion: 1
            defaults:
              outputMod: flat-per-site
            """;

        Assert.Throws<ConfigurationLoadException>(() =>
            _loader.LoadFromText(yaml, "unknown-property.yaml"));
    }

    [Fact]
    public void RejectsNullConfigurationSectionsInsteadOfReturningAnInvalidModel()
    {
        var exception = Assert.Throws<ConfigurationLoadException>(() =>
            _loader.LoadFromText("configVersion: 1\ndefaults: null", "null-defaults.yaml"));

        Assert.Contains("defaults", exception.Message);
        Assert.Contains("null", exception.Message);
    }

    private const string ValidConfiguration = """
        configVersion: 1
        collectionSettings:
          name: synthetic collection
        errorPagePatterns:
          - not-found
        junkPatterns:
          - .cookie-banner
        encodingFallbacks:
          global: windows-1252
          websites:
            church.org: iso-8859-1
        defaults:
          outputMode: mirrored-per-site
          maximumLinkDensity: 0.42
        profiles:
          historical-base:
            brandingPattern: Historical Archive
            excludeSelectors:
              - nav
              - .advertisement
          historical-article:
            extends: historical-base
            contentSelectors:
              - .article-body
            publicationSelectors:
              - publications
        websites:
          - name: church.org
            match:
              sourceDirectories:
                - church.org
              hostnames:
                - www.church.org
            output:
              directoryName: church.org
              mode: mirrored-per-site
            profile: article-main
            rules:
              - name: Articles
                match:
                  paths:
                    - articles/**
                  templateIds:
                    - article-template
                contentSelectors:
                  - "#article-body"
                  - .article-content
                pageTitle: A Specific Article
                brandingPattern: Historical Archive
            overrides:
              - match:
                  path: articles/1998/special.html
                pageTitle: Special Historical Article
                brandingPattern: Church Archive
                contentSelection:
                  mode: combine
                  selectors:
                    - "#special-heading"
                    - "#special-body"
                requireContentMatch: true
        """;
}
