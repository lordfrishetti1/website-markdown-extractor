namespace WebsiteMarkdownExtractor.Discovery;

public enum DuplicateKind
{
    Exact,
    Near
}

public sealed record DuplicateDocumentCandidate(
    string SourceSite,
    string SourceRelativePath,
    string Content,
    string? FinalFilename);

public sealed record DuplicateDocumentMatch(
    string SourceSite,
    string SourceRelativePath,
    string? FinalFilename,
    double Similarity,
    DuplicateKind Kind);

public sealed record DuplicateDocumentGroup(
    string GroupId,
    DuplicateKind Kind,
    IReadOnlyList<DuplicateDocumentMatch> Members);
