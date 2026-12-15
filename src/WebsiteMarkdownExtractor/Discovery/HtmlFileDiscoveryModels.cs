namespace WebsiteMarkdownExtractor.Discovery;

public sealed record DiscoveredHtmlFile(
    string SourceRelativePath,
    string AbsolutePath,
    bool IsReadable,
    string? FailureReason);

public sealed record HtmlFileDiscoveryDiagnostic(
    string? SourceRelativePath,
    string Message,
    bool IsError);

public enum WebsiteProcessingDisposition
{
    Full,
    Partial,
    Withheld
}

/// <summary>A nested source directory excluded from its parent website until ownership is resolved.</summary>
public sealed record ExcludedBoundary(
    string RelativeDirectory,
    string PhysicalDirectory,
    string ParentWebsite,
    string Reason,
    int ExcludedHtmlFileCount,
    IReadOnlyList<string> ExcludedHtmlFiles);

public sealed class WebsiteHtmlFileInventory
{
    public DiscoveredWebsite Website { get; }
    public IReadOnlyList<DiscoveredHtmlFile> HtmlFiles { get; }
    public IReadOnlyList<HtmlFileDiscoveryDiagnostic> Diagnostics { get; }
    public WebsiteProcessingDisposition Disposition { get; }
    public IReadOnlyList<ExcludedBoundary> ExcludedBoundaries { get; }
    public string? WithheldReason { get; }
    public int WithheldHtmlFileCount { get; }
    public bool IsWithheld => Disposition == WebsiteProcessingDisposition.Withheld;

    internal WebsiteHtmlFileInventory(
        DiscoveredWebsite website,
        IReadOnlyList<DiscoveredHtmlFile> htmlFiles,
        IReadOnlyList<HtmlFileDiscoveryDiagnostic> diagnostics,
        WebsiteProcessingDisposition disposition = WebsiteProcessingDisposition.Full,
        IReadOnlyList<ExcludedBoundary>? excludedBoundaries = null,
        string? withheldReason = null,
        int withheldHtmlFileCount = 0)
    {
        Website = website;
        HtmlFiles = htmlFiles;
        Diagnostics = diagnostics;
        Disposition = disposition;
        ExcludedBoundaries = excludedBoundaries ?? Array.Empty<ExcludedBoundary>();
        WithheldReason = withheldReason;
        WithheldHtmlFileCount = withheldHtmlFileCount;
    }
}

public sealed class HtmlFileDiscoveryResult
{
    public string SourceRoot { get; }
    public IReadOnlyList<WebsiteHtmlFileInventory> Websites { get; }
    public IReadOnlyList<HtmlFileDiscoveryDiagnostic> Diagnostics { get; }
    public bool IsValid => Diagnostics.All(diagnostic => !diagnostic.IsError);

    /// <summary>True when discovery failed before any website could be scanned.</summary>
    public bool HasFatalErrors => Websites.Count == 0 && Diagnostics.Any(diagnostic => diagnostic.IsError);

    /// <summary>Websites whose source files may be processed (fully or partially).</summary>
    public IReadOnlyList<WebsiteHtmlFileInventory> ProcessableWebsites =>
        Websites.Where(site => !site.IsWithheld && !site.Diagnostics.Any(item => item.IsError)).ToArray();

    public IReadOnlyList<WebsiteHtmlFileInventory> WithheldWebsites =>
        Websites.Where(site => site.IsWithheld).ToArray();

    /// <summary>Websites that were not withheld but hit a scanning error.</summary>
    public IReadOnlyList<WebsiteHtmlFileInventory> FailedWebsites =>
        Websites.Where(site => !site.IsWithheld && site.Diagnostics.Any(item => item.IsError)).ToArray();

    internal HtmlFileDiscoveryResult(
        string sourceRoot,
        IReadOnlyList<WebsiteHtmlFileInventory> websites,
        IReadOnlyList<HtmlFileDiscoveryDiagnostic> diagnostics)
    {
        SourceRoot = sourceRoot;
        Websites = websites;
        Diagnostics = diagnostics;
    }
}
