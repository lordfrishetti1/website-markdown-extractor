namespace WebsiteMarkdownExtractor.Safety;

public enum OutputOwnershipStatus
{
    NewOutput,
    OwnedAndMatched,
    ProvenanceMismatch,
    FrontmatterMismatch,
    OutputFingerprintMismatch,
    ManifestMismatch,
    ExpectedPathMismatch
}

public sealed record OutputOwnershipResult(
    OutputOwnershipStatus Status,
    bool IsSafeToWrite,
    string Message);
