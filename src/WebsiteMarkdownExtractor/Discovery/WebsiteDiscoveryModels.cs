namespace WebsiteMarkdownExtractor.Discovery;

public enum WebsiteEvidenceType
{
    ExplicitSourceDirectory,
    ExplicitHostname,
    HostnameDirectory,
    RootIndex,
    CanonicalUrl,
    OpenGraphUrl,
    BaseUrl,
    InternalLink,
    RecurringDomain,
    TopLevelDirectory
}

public sealed record WebsiteDiscoveryEvidence(
    WebsiteEvidenceType Type,
    string Detail,
    string? SourceRelativePath);

public sealed record WebsiteDiscoveryDiagnostic(
    string? SourceRelativePath,
    string Message,
    bool IsError);

public sealed class DiscoveredWebsite
{
    public string Name { get; }
    public IReadOnlyList<string> Hostnames { get; }
    public IReadOnlyList<string> SourceDirectories { get; }
    public string SourceDirectory => SourceDirectories[0];
    public string OutputDirectoryName { get; }
    public string OutputMode { get; }
    public double Confidence { get; }
    public bool IsProvisional { get; }
    public bool IsAmbiguous { get; }

    /// <summary>True when the only ambiguity is a nested (parent/child) boundary overlap.</summary>
    public bool IsBoundaryAmbiguityOnly { get; }
    public string? ConfiguredWebsiteName { get; }
    public IReadOnlyList<WebsiteDiscoveryEvidence> Evidence { get; }

    internal DiscoveredWebsite(
        string name,
        IReadOnlyList<string> hostnames,
        IReadOnlyList<string> sourceDirectories,
        string outputDirectoryName,
        string outputMode,
        double confidence,
        bool isProvisional,
        bool isAmbiguous,
        string? configuredWebsiteName,
        IReadOnlyList<WebsiteDiscoveryEvidence> evidence,
        bool isBoundaryAmbiguityOnly = false)
    {
        IsBoundaryAmbiguityOnly = isBoundaryAmbiguityOnly;
        Name = name;
        Hostnames = hostnames;
        SourceDirectories = sourceDirectories;
        OutputDirectoryName = outputDirectoryName;
        OutputMode = outputMode;
        Confidence = confidence;
        IsProvisional = isProvisional;
        IsAmbiguous = isAmbiguous;
        ConfiguredWebsiteName = configuredWebsiteName;
        Evidence = evidence;
    }
}

public sealed class CollectionDiscoveryResult
{
    public string SourceRoot { get; }
    public IReadOnlyList<DiscoveredWebsite> Websites { get; }
    public IReadOnlyList<WebsiteDiscoveryDiagnostic> Diagnostics { get; }
    public DiscoveryTrace Trace { get; }
    public bool IsValid => Diagnostics.All(diagnostic => !diagnostic.IsError);
    public bool HasAmbiguities => Websites.Any(website => website.IsAmbiguous);

    internal CollectionDiscoveryResult(
        string sourceRoot,
        IReadOnlyList<DiscoveredWebsite> websites,
        IReadOnlyList<WebsiteDiscoveryDiagnostic> diagnostics,
        DiscoveryTrace? trace = null)
    {
        SourceRoot = sourceRoot;
        Websites = websites;
        Diagnostics = diagnostics;
        Trace = trace ?? DiscoveryTrace.Empty;
    }
}
