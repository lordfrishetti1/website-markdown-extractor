using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class DuplicateDetectionService
{
    private const int MaximumNearComparisonWindow = 250;
    private const int MaximumNearMatchesPerDocument = 20;

    public DuplicateDetectionResult Detect(
        IReadOnlyList<DuplicateDocumentCandidate> candidates,
        double nearThreshold = 0.92)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        if (!double.IsFinite(nearThreshold) || nearThreshold is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(nearThreshold),
                "Near-duplicate threshold must be between 0 and 1.");
        }

        var normalized = candidates
            .Select(candidate => new NormalizedDocument(
                candidate,
                Normalize(candidate.Content),
                Fingerprint(candidate.Content)))
            .Where(item => item.Text.Length >= 40)
            .OrderBy(item => item.Candidate.SourceSite, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Candidate.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var exactGroups = normalized
            .GroupBy(item => item.Fingerprint, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select((group, index) => BuildGroup(
                "exact-" + (index + 1).ToString("D4"),
                DuplicateKind.Exact,
                1,
                group.Select(item => item.Candidate)))
            .ToList();

        var exactFingerprints = exactGroups
            .SelectMany(group => group.Members)
            .Select(member => (member.SourceSite, member.SourceRelativePath))
            .ToHashSet();

        var nearGroups = new List<DuplicateDocumentGroup>();
        var remaining = normalized
            .Where(item => !exactFingerprints.Contains(
                (item.Candidate.SourceSite, item.Candidate.SourceRelativePath)))
            .ToArray();
        var assigned = new HashSet<(string, string)>();

        foreach (var seed in remaining)
        {
            var seedIdentity = (seed.Candidate.SourceSite, seed.Candidate.SourceRelativePath);
            if (assigned.Contains(seedIdentity))
            {
                continue;
            }

            var members = new List<(NormalizedDocument Document, double Similarity)>
            {
                (seed, 1)
            };
            var comparisonCount = 0;
            foreach (var candidate in remaining)
            {
                var identity = (candidate.Candidate.SourceSite, candidate.Candidate.SourceRelativePath);
                if (identity == seedIdentity || assigned.Contains(identity))
                {
                    continue;
                }
                if (comparisonCount >= MaximumNearComparisonWindow ||
                    members.Count >= MaximumNearMatchesPerDocument)
                {
                    break;
                }
                comparisonCount++;
                var similarity = Similarity(seed.Text, candidate.Text);
                if (similarity >= nearThreshold)
                {
                    members.Add((candidate, similarity));
                    assigned.Add(identity);
                }
            }
            if (members.Count > 1)
            {
                assigned.Add(seedIdentity);
                var average = members.Min(item => item.Similarity);
                nearGroups.Add(BuildGroup(
                    "near-" + (nearGroups.Count + 1).ToString("D4"),
                    DuplicateKind.Near,
                    average,
                    members.Select(item => item.Document.Candidate),
                    members));
            }
        }

        return new DuplicateDetectionResult(
            exactGroups
                .Concat(nearGroups)
                .OrderBy(group => group.Kind)
                .ThenBy(group => group.GroupId, StringComparer.Ordinal)
                .ToArray());
    }

    private static DuplicateDocumentGroup BuildGroup(
        string groupId,
        DuplicateKind kind,
        double fallbackSimilarity,
        IEnumerable<DuplicateDocumentCandidate> candidates,
        IReadOnlyList<(NormalizedDocument Document, double Similarity)>? similarities = null)
    {
        var members = candidates
            .OrderBy(candidate => candidate.SourceSite, StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
            .Select(candidate =>
            {
                var similarity = similarities?.FirstOrDefault(item =>
                    item.Document.Candidate.SourceSite == candidate.SourceSite &&
                    item.Document.Candidate.SourceRelativePath == candidate.SourceRelativePath)
                    .Similarity ?? fallbackSimilarity;
                return new DuplicateDocumentMatch(
                    candidate.SourceSite,
                    candidate.SourceRelativePath,
                    candidate.FinalFilename,
                    similarity,
                    kind);
            })
            .ToArray();
        return new DuplicateDocumentGroup(groupId, kind, members);
    }

    private static string Normalize(string content)
    {
        var text = content;
        if (text.StartsWith("---", StringComparison.Ordinal))
        {
            var firstEnd = text.IndexOf("\n---", 3, StringComparison.Ordinal);
            if (firstEnd >= 0)
            {
                text = text[(firstEnd + 4)..];
            }
        }

        text = Regex.Replace(text, @"<[^>]+>", " ", RegexOptions.CultureInvariant);
        text = Regex.Replace(text, @"```.*?```", " ", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        text = Regex.Replace(text, @"!\[[^\]]*\]\([^)]*\)", " ", RegexOptions.CultureInvariant);
        text = Regex.Replace(text, @"\[[^\]]*\]\([^)]*\)", " ", RegexOptions.CultureInvariant);
        text = Regex.Replace(text, @"[#>*_~`|]", " ", RegexOptions.CultureInvariant);
        text = Regex.Replace(text, @"\s+", " ", RegexOptions.CultureInvariant);
        return text.Trim().ToLowerInvariant();
    }

    private static string Fingerprint(string content)
    {
        var normalized = Normalize(content);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }

    private static double Similarity(string left, string right)
    {
        var leftTokens = Tokenize(left);
        var rightTokens = Tokenize(right);
        if (leftTokens.Count == 0 || rightTokens.Count == 0)
        {
            return 0;
        }

        var intersection = leftTokens.Intersect(rightTokens, StringComparer.Ordinal).Count();
        var denominator = (double)(leftTokens.Count + rightTokens.Count - intersection);
        return denominator == 0 ? 0 : intersection / denominator;
    }

    private static HashSet<string> Tokenize(string text) =>
        Regex.Split(text, @"[^a-z0-9]+", RegexOptions.CultureInvariant)
            .Where(token => token.Length >= 2)
            .ToHashSet(StringComparer.Ordinal);

    private sealed record NormalizedDocument(
        DuplicateDocumentCandidate Candidate,
        string Text,
        string Fingerprint);
}

public sealed class DuplicateDetectionResult
{
    public IReadOnlyList<DuplicateDocumentGroup> Groups { get; }

    public DuplicateDetectionResult(IReadOnlyList<DuplicateDocumentGroup> groups)
    {
        Groups = groups;
    }
}
