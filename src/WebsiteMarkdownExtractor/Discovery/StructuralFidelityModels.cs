namespace WebsiteMarkdownExtractor.Discovery;

public sealed record StructuralFidelityResult(
    string Status,
    IReadOnlyList<string> Evidence);
