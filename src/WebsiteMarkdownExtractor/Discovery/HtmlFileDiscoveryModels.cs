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

public sealed class WebsiteHtmlFileInventory
{
    public DiscoveredWebsite Website { get; }
    public IReadOnlyList<DiscoveredHtmlFile> HtmlFiles { get; }
    public IReadOnlyList<HtmlFileDiscoveryDiagnostic> Diagnostics { get; }

    internal WebsiteHtmlFileInventory(
        DiscoveredWebsite website,
        IReadOnlyList<DiscoveredHtmlFile> htmlFiles,
        IReadOnlyList<HtmlFileDiscoveryDiagnostic> diagnostics)
    {
        Website = website;
        HtmlFiles = htmlFiles;
        Diagnostics = diagnostics;
    }
}

public sealed class HtmlFileDiscoveryResult
{
    public string SourceRoot { get; }
    public IReadOnlyList<WebsiteHtmlFileInventory> Websites { get; }
    public IReadOnlyList<HtmlFileDiscoveryDiagnostic> Diagnostics { get; }
    public bool IsValid => Diagnostics.All(diagnostic => !diagnostic.IsError);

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
