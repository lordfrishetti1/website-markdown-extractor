using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Tests.Configuration;

public sealed class ConfigurationValidatorTests
{
    private readonly YamlConfigurationLoader _loader = new();
    private readonly ConfigurationValidator _validator = new();

    [Fact]
    public void AcceptsAValidConfiguration()
    {
        var result = Validate(ValidConfiguration);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void ReportsInvalidEnumWithFileSectionPropertyAndReason()
    {
        var result = Validate(ValidConfiguration.Replace("outputMode: flat-per-site", "outputMode: flat-everywhere"));

        var error = Assert.Single(result.Errors);
        Assert.Equal("synthetic.yaml", error.File);
        Assert.Equal("defaults", error.Section);
        Assert.Equal("outputMode", error.Property);
        Assert.Contains("Allowed values", error.Reason);
    }

    [Fact]
    public void ReportsUnsupportedAndCaseInsensitiveDuplicateEncodingFallbacks()
    {
        const string yaml = """
            configVersion: 1
            encodingFallbacks:
              global: not-a-real-encoding
              websites:
                church.org: windows-1252
                CHURCH.ORG: utf-8
            """;

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error =>
            error.Section == "encodingFallbacks" &&
            error.Property == "global" &&
            error.Reason.Contains("unsupported", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, error =>
            error.Section == "encodingFallbacks" &&
            error.Property == "websites.CHURCH.ORG" &&
            error.Reason.Contains("unique ignoring case", StringComparison.Ordinal));
    }

    [Fact]
    public void ReportsInvalidCssSelectors()
    {
        const string yaml = """
            configVersion: 1
            profiles:
              invalid:
                contentSelectors:
                  - ":not("
            """;
        var result = Validate(yaml);

        Assert.Contains(result.Errors, error =>
            error.Section == "profiles.invalid" &&
            error.Property == "contentSelectors[0]" &&
            error.Reason.Contains("Invalid CSS selector", StringComparison.Ordinal));
    }

    [Fact]
    public void ReportsMalformedPathPatterns()
    {
        var result = Validate(ValidConfiguration.Replace("articles/**", "../outside/**"));

        Assert.Contains(result.Errors, error =>
            error.Section == "websites[0].rules[0]" &&
            error.Property == "match.paths[0]" &&
            error.Reason.Contains("must not contain", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RejectsDoubleStarInsidePathSegment()
    {
        var result = Validate(ValidConfiguration.Replace("articles/**", "articles/**-draft"));

        Assert.Contains(result.Errors, error =>
            error.Property == "match.paths[0]" &&
            error.Reason.Contains("'**' must be a complete path segment", StringComparison.Ordinal));
    }

    [Fact]
    public void ReportsInvalidRuleMatchDimensions()
    {
        const string yaml = """
            configVersion: 1
            websites:
              - name: site
                match:
                  sourceDirectories: [site]
                output:
                  directoryName: site
                rules:
                  - name: Invalid match
                    match:
                      fileNames: [articles/page.html]
                      classTokens: ["two tokens"]
                      canonicalUrls: [/relative/path]
            """;

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error =>
            error.Property.StartsWith("match.fileNames", StringComparison.Ordinal) &&
            error.Reason.Contains("literal", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error =>
            error.Property.StartsWith("match.classTokens", StringComparison.Ordinal) &&
            error.Reason.Contains("one token", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error =>
            error.Property.StartsWith("match.canonicalUrls", StringComparison.Ordinal) &&
            error.Reason.Contains("absolute HTTP or HTTPS", StringComparison.Ordinal));
    }

    [Fact]
    public void ReportsMissingProfileReferencesFromWebsitesAndRules()
    {
        const string yaml = """
            configVersion: 1
            websites:
              - name: site
                match:
                  sourceDirectories:
                    - site
                output:
                  directoryName: site
                profile: missing-profile
                rules:
                  - name: Articles
                    profile: also-missing
                    match:
                      paths:
                        - articles/**
            """;
        var result = Validate(yaml);

        Assert.Contains(result.Errors, error => error.Property == "profile" && error.Reason.Contains("missing-profile"));
        Assert.Contains(result.Errors, error => error.Property == "profile" && error.Reason.Contains("also-missing"));
    }

    [Fact]
    public void ReportsCircularProfileInheritance()
    {
        const string yaml = """
            configVersion: 1
            profiles:
              first:
                extends: second
              second:
                extends: first
            """;

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error =>
            error.Section == "profiles" &&
            error.Property.EndsWith(".extends", StringComparison.Ordinal) &&
            error.Reason.Contains("Circular", StringComparison.Ordinal));
    }

    [Fact]
    public void ReportsCaseInsensitiveDuplicateNamesAndMappings()
    {
        const string yaml = """
            configVersion: 1
            profiles:
              Article:
                contentSelectors:
                  - article
              article:
                contentSelectors:
                  - main
            websites:
              - name: Site
                match:
                  sourceDirectories:
                    - church.org
                output:
                  directoryName: church.org
              - name: site
                match:
                  sourceDirectories:
                    - CHURCH.ORG
                output:
                  directoryName: another-site
            """;

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error => error.Section == "profiles" && error.Reason.Contains("Duplicate profile"));
        Assert.Contains(result.Errors, error => error.Property == "name" && error.Reason.Contains("Duplicate website"));
        Assert.Contains(result.Errors, error => error.Property.Contains("sourceDirectories") && error.Reason.Contains("duplicates a mapping"));
    }

    [Fact]
    public void ReportsDuplicateRuleNamesWithinAWebsite()
    {
        const string yaml = """
            configVersion: 1
            websites:
              - name: site
                match:
                  hostnames:
                    - site.example
                output:
                  directoryName: site
                rules:
                  - name: Articles
                    match:
                      paths:
                        - articles/**
                  - name: articles
                    match:
                      paths:
                        - archive/**
            """;

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error => error.Reason.Contains("Duplicate rule name"));
    }

    [Fact]
    public void RejectsContradictoryDestructiveRerunSettingsAndInvalidThresholds()
    {
        const string yaml = """
            configVersion: 1
            defaults:
              preserveEstablishedNames: false
              deleteMissingOutputs: true
              minimumContentCharacters: -1
              maximumLinkDensity: 1.5
            """;

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error => error.Property == "preserveEstablishedNames");
        Assert.Contains(result.Errors, error => error.Property == "deleteMissingOutputs");
        Assert.Contains(result.Errors, error => error.Property == "minimumContentCharacters");
        Assert.Contains(result.Errors, error => error.Property == "maximumLinkDensity");
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("CON")]
    [InlineData("nested/site")]
    [InlineData(@"C:\outside")]
    public void RejectsUnsafeOutputDirectoryNames(string directoryName)
    {
        var yaml = ValidConfiguration.Replace("directoryName: church.org", $"directoryName: '{directoryName}'");

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error =>
            error.Property == "output.directoryName" &&
            error.Reason.Contains("Output directory name", StringComparison.Ordinal));
    }

    [Fact]
    public void ReportsCaseAndUnicodeNormalizedOutputDirectoryCollisions()
    {
        const string yaml = """
            configVersion: 1
            websites:
              - name: first
                match:
                  sourceDirectories:
                    - first
                output:
                  directoryName: Café
              - name: second
                match:
                  sourceDirectories:
                    - second
                output:
                  directoryName: CAFÉ
            """;

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error =>
            error.Property == "output.directoryName" &&
            error.Reason.Contains("collides", StringComparison.Ordinal));
    }

    [Fact]
    public void ReportsDuplicateHostnamesAndOutputDirectories()
    {
        const string yaml = """
            configVersion: 1
            websites:
              - name: first
                match:
                  hostnames:
                    - www.example.org
                output:
                  directoryName: example
              - name: second
                match:
                  hostnames:
                    - WWW.EXAMPLE.ORG.
                output:
                  directoryName: EXAMPLE
            """;

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error => error.Property.Contains("hostnames") && error.Reason.Contains("duplicates"));
        Assert.Contains(result.Errors, error => error.Property == "output.directoryName" && error.Reason.Contains("collides"));
    }

    [Fact]
    public void RejectsImpossibleRequiredContentAndCombineSelectorSettings()
    {
        const string yaml = """
            configVersion: 1
            websites:
              - name: site
                match:
                  sourceDirectories:
                    - site
                output:
                  directoryName: site
                overrides:
                  - match:
                      path: articles/**
                    requireContentMatch: true
                    contentSelection:
                      mode: combine
            """;

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error => error.Property == "requireContentMatch");
        Assert.Contains(result.Errors, error => error.Property == "contentSelection.selectors");
    }

    [Fact]
    public void ReportsEmptyConfiguredTitleAndNonDescriptiveBrandingPattern()
    {
        const string yaml = """
            configVersion: 1
            profiles:
              site:
                brandingPattern: "| - :"
            websites:
              - name: site
                match:
                  sourceDirectories: [site]
                output:
                  directoryName: site
                rules:
                  - name: Page
                    match:
                      paths: [page.html]
                    pageTitle: " "
            """;

        var result = Validate(yaml);

        Assert.Contains(result.Errors, error =>
            error.Section == "websites[0].rules[0]" &&
            error.Property == "pageTitle");
        Assert.Contains(result.Errors, error =>
            error.Section == "profiles.site" &&
            error.Property == "brandingPattern");
    }

    private ConfigurationValidationResult Validate(string yaml) =>
        _validator.Validate(_loader.LoadFromText(yaml, "synthetic.yaml"), "synthetic.yaml");

    private const string ValidConfiguration = """
        configVersion: 1
        defaults:
          outputMode: flat-per-site
        profiles:
          article:
            contentSelectors:
              - article
        websites:
          - name: church.org
            match:
              sourceDirectories:
                - church.org
              hostnames:
                - church.org
            output:
              directoryName: church.org
              mode: flat-per-site
            profile: article
            rules:
              - name: Articles
                match:
                  paths:
                    - articles/**
                contentSelectors:
                  - article h1
        """;
}
