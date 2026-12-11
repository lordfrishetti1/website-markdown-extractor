using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Tests.Configuration;

public sealed class PageConfigurationResolverTests
{
    private readonly PageConfigurationResolver _resolver = new();

    [Fact]
    public void AppliesPageRuleAndProfilePrecedenceAndReportsSources()
    {
        var configuration = CreateConfiguration();
        configuration.Profiles["base"] = new ExtractionProfile
        {
            ExcludeSelectors = new List<string> { ".base-junk" }
        };
        configuration.Profiles["site"] = new ExtractionProfile
        {
            Extends = "base",
            TitleSelectors = new List<string> { ".profile-title" }
        };

        var website = CreateWebsite();
        website.Profile = "site";
        website.Output.Mode = "mirrored-per-site";
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "By template",
            Match = new RuleMatchConfiguration
            {
                TemplateIds = new List<string> { "article-template" }
            },
            ContentSelectors = new List<string> { ".template-content" },
            TitleSelectors = new List<string> { ".template-title" }
        });
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "By path",
            Match = new RuleMatchConfiguration
            {
                Paths = new List<string> { "articles/**" }
            },
            ContentSelectors = new List<string> { ".path-content" }
        });
        website.Overrides.Add(new PageOverrideConfiguration
        {
            Match = new PageMatchConfiguration { Path = "articles/one.html" },
            TitleSelectors = new List<string> { ".override-title" }
        });
        configuration.Websites.Add(website);

        var result = _resolver.Resolve(configuration, CreatePage(
            path: "articles/one.html",
            templateId: "article-template",
            html: "<main><article class='path-content'><h1 class='override-title'>Text</h1></article></main>"));

        Assert.Equal(ConfigurationResolutionStatus.Resolved, result.Status);
        Assert.Equal(new[] { "By path", "By template" }, result.MatchingRules);
        Assert.Equal(new[] { ".path-content" }, result.Profile.ContentSelectors.Value);
        Assert.Equal("website:site.rule:By path", result.Profile.ContentSelectors.Source);
        Assert.Equal(new[] { ".override-title" }, result.Profile.TitleSelectors.Value);
        Assert.Equal("website:site.override[0]", result.Profile.TitleSelectors.Source);
        Assert.Equal(new[] { ".base-junk" }, result.Profile.ExcludeSelectors.Value);
        Assert.Equal("profile:base", result.Profile.ExcludeSelectors.Source);
        Assert.Equal("defaults", result.Defaults.Source);
        Assert.Equal("mirrored-per-site", result.OutputMode.Value);
        Assert.Equal("website:site.output.mode", result.OutputMode.Source);
    }

    [Fact]
    public void ResolvesConfiguredPageTitleAndBrandingAtTheHighestSpecificity()
    {
        var configuration = CreateConfiguration();
        configuration.Profiles["site"] = new ExtractionProfile
        {
            BrandingPattern = "Profile Brand"
        };
        var website = CreateWebsite();
        website.Profile = "site";
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "Article title",
            Match = new RuleMatchConfiguration { Paths = new List<string> { "articles/**" } },
            PageTitle = "Rule title",
            BrandingPattern = "Rule Brand"
        });
        website.Overrides.Add(new PageOverrideConfiguration
        {
            Match = new PageMatchConfiguration { Path = "articles/special.html" },
            PageTitle = "Exact configured title",
            BrandingPattern = "Override Brand"
        });
        configuration.Websites.Add(website);

        var result = _resolver.Resolve(configuration, CreatePage("articles/special.html"));

        Assert.Equal("Exact configured title", result.Profile.PageTitle.Value);
        Assert.Equal("website:site.override[0]", result.Profile.PageTitle.Source);
        Assert.Equal("Override Brand", result.Profile.BrandingPattern.Value);
        Assert.Equal("website:site.override[0]", result.Profile.BrandingPattern.Source);
    }

    [Fact]
    public void PrefersExactPathRulesOverBroaderPathRules()
    {
        var configuration = CreateConfiguration();
        var website = CreateWebsite();
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "Broad",
            Match = new RuleMatchConfiguration { Paths = new List<string> { "articles/**" } },
            ContentSelectors = new List<string> { ".broad" }
        });
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "Exact",
            Match = new RuleMatchConfiguration { Paths = new List<string> { "articles/page.html" } },
            ContentSelectors = new List<string> { ".exact" }
        });
        configuration.Websites.Add(website);

        var result = _resolver.Resolve(configuration, CreatePage(
            path: "articles/page.html",
            html: "<main class='exact'></main>"));

        Assert.Equal("Exact", result.MatchingRules[0]);
        Assert.Equal(new[] { ".exact" }, result.Profile.ContentSelectors.Value);
        Assert.Equal("website:site.rule:Exact", result.Profile.ContentSelectors.Source);
    }

    [Fact]
    public void AppliesTemplateWebsiteRuleAndProfileFallbackPrecedence()
    {
        var configuration = CreateConfiguration();
        configuration.Profiles["site"] = new ExtractionProfile
        {
            ContentSelectors = new List<string> { ".profile" }
        };
        var website = CreateWebsite();
        website.Profile = "site";
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "By template",
            Match = new RuleMatchConfiguration
            {
                TemplateIds = new List<string> { "article-template" }
            },
            ContentSelectors = new List<string> { ".template" }
        });
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "By metadata",
            Match = new RuleMatchConfiguration
            {
                Metadata = new Dictionary<string, string> { ["kind"] = "article" }
            },
            ContentSelectors = new List<string> { ".website-rule" }
        });
        configuration.Websites.Add(website);

        var templateResult = _resolver.Resolve(configuration, CreatePage(
            path: "page.html",
            templateId: "article-template",
            html: "<article class='template'></article>",
            metadata: new Dictionary<string, string> { ["kind"] = "article" }));
        var metadataResult = _resolver.Resolve(configuration, CreatePage(
            path: "page.html",
            html: "<article class='website-rule'></article>",
            metadata: new Dictionary<string, string> { ["kind"] = "article" }));
        var profileResult = _resolver.Resolve(configuration, CreatePage(
            path: "page.html",
            html: "<article class='profile'></article>",
            metadata: new Dictionary<string, string> { ["kind"] = "sermon" }));

        Assert.Equal("website:site.rule:By template", templateResult.Profile.ContentSelectors.Source);
        Assert.Equal("website:site.rule:By metadata", metadataResult.Profile.ContentSelectors.Source);
        Assert.Equal("profile:site", profileResult.Profile.ContentSelectors.Source);
    }

    [Theory]
    [InlineData("archive/19??/**", "archive/1998/print.html", true)]
    [InlineData("legacy/*/index.html", "legacy/old/index.html", true)]
    [InlineData("**/print.html", "print.html", true)]
    [InlineData("articles/**", "sermons/page.html", false)]
    [InlineData("archive/19??/**", "archive/198/print.html", false)]
    public void MatchesSupportedPathGlobs(string pattern, string path, bool shouldMatch)
    {
        var configuration = CreateConfiguration();
        var website = CreateWebsite();
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "Glob",
            Match = new RuleMatchConfiguration { Paths = new List<string> { pattern } },
            ContentSelectors = new List<string> { "article" }
        });
        configuration.Websites.Add(website);

        var result = _resolver.Resolve(configuration, CreatePage(path: path, html: "<article>Text</article>"));

        Assert.Equal(shouldMatch, result.MatchingRules.Contains("Glob"));
    }

    [Fact]
    public void MatchesHostSourceFilenameExtensionTemplateSelectorIdClassMetadataAndUrls()
    {
        var configuration = CreateConfiguration();
        var website = CreateWebsite();
        website.Match.SourceDirectories.Add("archive");
        website.Match.Hostnames.Add("example.org");
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "All dimensions",
            Match = new RuleMatchConfiguration
            {
                SourceDirectories = new List<string> { "archive" },
                Hostnames = new List<string> { "www.example.org" },
                Paths = new List<string> { "articles/**" },
                FileNames = new List<string> { "Page.HTML" },
                FileExtensions = new List<string> { "html" },
                TemplateIds = new List<string> { "article-template" },
                Selectors = new List<string> { "main article" },
                Ids = new List<string> { "story" },
                ClassTokens = new List<string> { "entry" },
                Metadata = new Dictionary<string, string> { ["kind"] = "news" },
                CanonicalUrls = new List<string> { "https://example.org/articles/page" },
                OriginalUrls = new List<string> { "http://legacy.example.org/page" }
            },
            ContentSelectors = new List<string> { "#story" }
        });
        configuration.Websites.Add(website);

        var page = CreatePage(
            path: "articles/2026/Page.html",
            templateId: "article-template",
            html: "<main><article id='story' class='entry'></article></main>");
        page = new PageMatchContext
        {
            Hostname = "WWW.Example.org.",
            SourceDirectory = "archive",
            RelativeSourcePath = page.RelativeSourcePath,
            TemplateId = page.TemplateId,
            Metadata = new Dictionary<string, string> { ["kind"] = "news" },
            CanonicalUrl = "https://example.org/articles/page",
            OriginalUrl = "http://legacy.example.org/page",
            Document = page.Document
        };

        var result = _resolver.Resolve(configuration, page);

        Assert.Equal(ConfigurationResolutionStatus.Resolved, result.Status);
        Assert.Contains("All dimensions", result.MatchingRules);

        var metadataMismatch = new PageMatchContext
        {
            Hostname = page.Hostname,
            SourceDirectory = page.SourceDirectory,
            RelativeSourcePath = page.RelativeSourcePath,
            TemplateId = page.TemplateId,
            Metadata = new Dictionary<string, string> { ["KIND"] = "article" },
            CanonicalUrl = page.CanonicalUrl,
            OriginalUrl = page.OriginalUrl,
            Document = page.Document
        };
        var nonmatchingResult = _resolver.Resolve(configuration, metadataMismatch);
        Assert.DoesNotContain("All dimensions", nonmatchingResult.MatchingRules);
    }

    [Fact]
    public void ReportsEqualSpecificityConflictsAndRoutesThePageToReview()
    {
        var configuration = CreateConfiguration();
        var website = CreateWebsite();
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "First",
            Match = new RuleMatchConfiguration { Paths = new List<string> { "articles/**" } },
            ContentSelectors = new List<string> { ".first" }
        });
        website.Rules.Add(new WebsiteRuleConfiguration
        {
            Name = "Second",
            Match = new RuleMatchConfiguration { Paths = new List<string> { "articles/**" } },
            ContentSelectors = new List<string> { ".second" }
        });
        configuration.Websites.Add(website);

        var result = _resolver.Resolve(configuration, CreatePage(
            path: "articles/page.html",
            html: "<main><article class='first'>One</article><article class='second'>Two</article></main>"));

        Assert.Equal(ConfigurationResolutionStatus.Ambiguous, result.Status);
        Assert.True(result.NeedsReview);
        Assert.Empty(result.ContentCandidates);
        Assert.Contains(result.Diagnostics, message => message.Contains("Equally specific rules conflict"));
    }

    [Fact]
    public void UsesFirstMatchingSelectorInConfiguredOrder()
    {
        var configuration = CreateConfiguration();
        var website = CreateWebsite();
        website.Profile = "ordered";
        configuration.Profiles["ordered"] = new ExtractionProfile
        {
            ContentSelectors = new List<string> { ".second", ".first" }
        };
        configuration.Websites.Add(website);

        var result = _resolver.Resolve(configuration, CreatePage(
            path: "page.html",
            html: "<main><article class='first' id='first'></article><article class='second' id='second'></article></main>"));

        Assert.Equal(new[] { ".second", ".first" }, result.MatchedContentSelectors);
        Assert.Equal("second", Assert.Single(result.ContentCandidates).Id);
    }

    [Fact]
    public void CombinesSelectorsInOrderWithoutDuplicatingNestedContent()
    {
        var configuration = CreateConfiguration();
        var website = CreateWebsite();
        website.Profile = "combined";
        configuration.Profiles["combined"] = new ExtractionProfile
        {
            ContentSelection = new ContentSelectionConfiguration
            {
                Mode = "combine",
                Selectors = new List<string> { "#heading", "#container", "#container p", "#footer" }
            }
        };
        configuration.Websites.Add(website);

        var result = _resolver.Resolve(configuration, CreatePage(
            path: "page.html",
            html: "<h1 id='heading'>Title</h1><article id='container'><p>Body</p></article><footer id='footer'>Notes</footer>"));

        Assert.Equal(new[] { "heading", "container", "footer" }, result.ContentCandidates.Select(element => element.Id));
    }

    [Fact]
    public void RequiredContentSelectorMissRoutesToReviewWithoutSelectingBody()
    {
        var configuration = CreateConfiguration();
        var website = CreateWebsite();
        website.Overrides.Add(new PageOverrideConfiguration
        {
            Match = new PageMatchConfiguration { Path = "articles/**" },
            ContentSelectors = new List<string> { ".missing-content" },
            RequireContentMatch = true
        });
        configuration.Websites.Add(website);

        var result = _resolver.Resolve(configuration, CreatePage(
            path: "articles/page.html",
            html: "<body><p>Do not use the body fallback.</p></body>"));

        Assert.True(result.NeedsReview);
        Assert.Equal(new[] { ".missing-content" }, result.FailedContentSelectors);
        Assert.Empty(result.ContentCandidates);
        Assert.Contains(result.Diagnostics, message => message.Contains("NEEDS-REVIEW"));
    }

    [Fact]
    public void InheritsProfileValuesAndOverridesOnlyConfiguredFields()
    {
        var configuration = CreateConfiguration();
        configuration.Profiles["base"] = new ExtractionProfile
        {
            ContentSelectors = new List<string> { ".base-content" },
            TitleSelectors = new List<string> { ".base-title" }
        };
        configuration.Profiles["child"] = new ExtractionProfile
        {
            Extends = "base",
            ContentSelectors = new List<string> { ".child-content" }
        };
        var website = CreateWebsite();
        website.Profile = "child";
        configuration.Websites.Add(website);

        var result = _resolver.Resolve(configuration, CreatePage(
            path: "page.html",
            html: "<article class='child-content'><h1 class='base-title'>Title</h1></article>"));

        Assert.Equal(new[] { ".child-content" }, result.Profile.ContentSelectors.Value);
        Assert.Equal("profile:child", result.Profile.ContentSelectors.Source);
        Assert.Equal(new[] { ".base-title" }, result.Profile.TitleSelectors.Value);
        Assert.Equal("profile:base", result.Profile.TitleSelectors.Source);
    }

    [Fact]
    public void LoadsAndValidatesExtendedRuleMatchSchema()
    {
        const string yaml = """
            configVersion: 1
            websites:
              - name: site
                match:
                  sourceDirectories: [archive]
                output:
                  directoryName: site
                rules:
                  - name: Metadata rule
                    match:
                      metadata:
                        section: sermons
                      fileNames: [index.html]
                      selectors: [main]
                      classTokens: [content]
                      canonicalUrls: [https://example.org/sermons]
            """;

        var loader = new YamlConfigurationLoader();
        var configuration = loader.LoadFromText(yaml);
        var validation = new ConfigurationValidator().Validate(configuration, "synthetic.yaml");

        Assert.True(validation.IsValid, string.Join(Environment.NewLine, validation.Errors));
        Assert.Equal("sermons", configuration.Websites[0].Rules[0].Match.Metadata["section"]);
        Assert.Equal("index.html", Assert.Single(configuration.Websites[0].Rules[0].Match.FileNames));
    }

    private static ExtractorConfiguration CreateConfiguration() => new()
    {
        ConfigVersion = 1
    };

    private static WebsiteConfiguration CreateWebsite() => new()
    {
        Name = "site",
        Match = new WebsiteMatchConfiguration
        {
            SourceDirectories = new List<string> { "site" }
        },
        Output = new WebsiteOutputConfiguration { DirectoryName = "site" }
    };

    private static PageMatchContext CreatePage(
        string path,
        string? templateId = null,
        string html = "<html><body></body></html>",
        IReadOnlyDictionary<string, string>? metadata = null) =>
        new()
        {
            WebsiteName = "site",
            SourceDirectory = "site",
            RelativeSourcePath = path,
            TemplateId = templateId,
            Metadata = metadata ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            Document = new HtmlParser().ParseDocument(html)
        };
}
