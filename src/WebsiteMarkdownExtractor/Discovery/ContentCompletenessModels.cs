namespace WebsiteMarkdownExtractor.Discovery;

public sealed record ContentCompletenessResult(
    string Status,
    double RetentionRatio,
    IReadOnlyList<string> Evidence);
