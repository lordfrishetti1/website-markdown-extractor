namespace WebsiteMarkdownExtractor.Configuration;

public sealed class ExtractorConfiguration
{
    public int? ConfigVersion { get; set; }
    public ExtractorDefaults Defaults { get; set; } = new();
    public Dictionary<string, ExtractionProfile> Profiles { get; set; } = new();
    public List<WebsiteConfiguration> Websites { get; set; } = new();
    public Dictionary<string, string> CollectionSettings { get; set; } = new();
    public List<string> ErrorPagePatterns { get; set; } = new();
    public List<string> JunkPatterns { get; set; } = new();
    public EncodingFallbackConfiguration EncodingFallbacks { get; set; } = new();
}

public sealed class ExtractorDefaults
{
    public string OutputMode { get; set; } = "flat-per-site";
    public string FilenameSource { get; set; } = "title";
    public string RerunPolicy { get; set; } = "changed";
    public string ModifiedOutputAction { get; set; } = "review";
    public string MissingSourceAction { get; set; } = "preserve";
    public bool PreserveEstablishedNames { get; set; } = true;
    public bool DeleteMissingOutputs { get; set; }
    public string CollisionStrategy { get; set; } = "meaningful-path";
    public bool StableSuffixFallback { get; set; } = true;
    public bool PreserveLinks { get; set; } = true;
    public bool PreserveImages { get; set; } = true;
    public string MissingImageAction { get; set; } = "preserve";
    public bool PreserveTables { get; set; } = true;
    public string LowConfidenceAction { get; set; } = "review";
    public int MinimumContentCharacters { get; set; } = 200;
    public double MaximumLinkDensity { get; set; } = 0.60;
    public string LanguageFilter { get; set; } = "preserve";
    public double NearDuplicateThreshold { get; set; } = 0.92;
    public string OutputQualityMode { get; set; } = "balanced";
    public int MaximumConcurrency { get; set; } = 4;
}

public sealed class EncodingFallbackConfiguration
{
    public string? Global { get; set; }
    public Dictionary<string, string> Websites { get; set; } = new();
}

public sealed class ExtractionProfile
{
    public string? Extends { get; set; }
    public List<string> ContentSelectors { get; set; } = new();
    public ContentSelectionConfiguration? ContentSelection { get; set; }
    public List<string> TitleSelectors { get; set; } = new();
    public string? BrandingPattern { get; set; }
    public List<string> AuthorSelectors { get; set; } = new();
    public List<string> DateSelectors { get; set; } = new();
    public List<string> PublicationSelectors { get; set; } = new();
    public List<string> ExcludeSelectors { get; set; } = new();
}

public sealed class ContentSelectionConfiguration
{
    public string Mode { get; set; } = "first-match";
    public List<string> Selectors { get; set; } = new();
}

public sealed class WebsiteConfiguration
{
    public string? Name { get; set; }
    public WebsiteMatchConfiguration Match { get; set; } = new();
    public WebsiteOutputConfiguration Output { get; set; } = new();
    public string? Profile { get; set; }
    public List<WebsiteRuleConfiguration> Rules { get; set; } = new();
    public List<PageOverrideConfiguration> Overrides { get; set; } = new();
}

public sealed class WebsiteMatchConfiguration
{
    public List<string> SourceDirectories { get; set; } = new();
    public List<string> Hostnames { get; set; } = new();
}

public sealed class WebsiteOutputConfiguration
{
    public string? DirectoryName { get; set; }
    public string? Mode { get; set; }
}

public sealed class WebsiteRuleConfiguration
{
    public string? Name { get; set; }
    public RuleMatchConfiguration Match { get; set; } = new();
    public string? Profile { get; set; }
    public List<string> ContentSelectors { get; set; } = new();
    public ContentSelectionConfiguration? ContentSelection { get; set; }
    public List<string> TitleSelectors { get; set; } = new();
    public string? PageTitle { get; set; }
    public string? BrandingPattern { get; set; }
    public List<string> AuthorSelectors { get; set; } = new();
    public List<string> DateSelectors { get; set; } = new();
    public List<string> PublicationSelectors { get; set; } = new();
    public List<string> ExcludeSelectors { get; set; } = new();
}

public sealed class RuleMatchConfiguration
{
    public List<string> SourceDirectories { get; set; } = new();
    public List<string> Hostnames { get; set; } = new();
    public List<string> Paths { get; set; } = new();
    public List<string> FileNames { get; set; } = new();
    public List<string> FileExtensions { get; set; } = new();
    public List<string> TemplateIds { get; set; } = new();
    public List<string> Selectors { get; set; } = new();
    public List<string> Ids { get; set; } = new();
    public List<string> ClassTokens { get; set; } = new();
    public Dictionary<string, string> Metadata { get; set; } = new();
    public List<string> CanonicalUrls { get; set; } = new();
    public List<string> OriginalUrls { get; set; } = new();
}

public sealed class PageOverrideConfiguration
{
    public PageMatchConfiguration Match { get; set; } = new();
    public List<string> ContentSelectors { get; set; } = new();
    public ContentSelectionConfiguration? ContentSelection { get; set; }
    public List<string> TitleSelectors { get; set; } = new();
    public string? PageTitle { get; set; }
    public string? BrandingPattern { get; set; }
    public List<string> AuthorSelectors { get; set; } = new();
    public List<string> DateSelectors { get; set; } = new();
    public List<string> PublicationSelectors { get; set; } = new();
    public List<string> ExcludeSelectors { get; set; } = new();
    public bool? RequireContentMatch { get; set; }
}

public sealed class PageMatchConfiguration
{
    public string? Path { get; set; }
}
