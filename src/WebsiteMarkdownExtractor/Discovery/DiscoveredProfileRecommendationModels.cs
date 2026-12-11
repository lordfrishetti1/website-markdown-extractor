namespace WebsiteMarkdownExtractor.Discovery;

public sealed record RecommendationWebsiteIdentity(
    string Name,
    IReadOnlyList<string> Hostnames,
    IReadOnlyList<string> SourceDirectories);

public sealed record DiscoveredProfileRecommendation(
    string TemplateId,
    int PageCount,
    IReadOnlyList<string> CandidateContentSelectors,
    IReadOnlyList<string> CandidateTitleSelectors,
    IReadOnlyList<string> RecurringExclusions,
    double Confidence,
    IReadOnlyList<string> RepresentativeSourcePaths,
    IReadOnlyList<string> Warnings);

public sealed record DiscoveredProfileRecommendationsDocument(
    string Kind,
    int RecommendationVersion,
    string Trust,
    RecommendationWebsiteIdentity Website,
    IReadOnlyList<DiscoveredProfileRecommendation> Recommendations);

public sealed record DiscoveredProfileRecommendationWriteResult(
    bool WasWritten,
    string? OutputPath,
    string? Message);
