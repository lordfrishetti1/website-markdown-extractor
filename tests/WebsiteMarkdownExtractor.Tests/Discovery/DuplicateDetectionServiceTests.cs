using WebsiteMarkdownExtractor.Discovery;

namespace WebsiteMarkdownExtractor.Tests.Discovery;

public sealed class DuplicateDetectionServiceTests
{
    private readonly DuplicateDetectionService _detector = new();

    [Fact]
    public void FormattingDifferencesProduceAnExactDuplicate()
    {
        var one = Candidate("one.example", "one.html", "# Article\n\nA historical **sentence** with exact meaning.\n");
        var two = Candidate("two.example", "two.html", "---\ntitle: \"Different header\"\n---\nArticle\n\nA historical sentence with exact meaning.\n");

        var result = _detector.Detect(new[] { one, two });

        var exact = Assert.Single(result.Groups);
        Assert.Equal(DuplicateKind.Exact, exact.Kind);
        Assert.Equal(2, exact.Members.Count);
        Assert.All(exact.Members, member => Assert.True(member.Similarity == 1));
    }

    [Fact]
    public void SameBoilerplateWithoutMeaningfulContentIsNotAnExactDuplicate()
    {
        var one = Candidate("one.example", "one.html", "Home About Contact");
        var two = Candidate("two.example", "two.html", "Home About Contact");

        var result = _detector.Detect(new[] { one, two });

        Assert.Empty(result.Groups);
    }

    [Fact]
    public void CrossSiteExactDuplicatesPreserveEveryProvenanceReference()
    {
        var content = RepeatWords("A meaningful historical article for every reader", 20);
        var one = Candidate("church-a.example", "sermon/a.html", content);
        var two = Candidate("church-b.example", "sermon/b.html", content);

        var result = _detector.Detect(new[] { one, two });

        var exact = Assert.Single(result.Groups);
        Assert.Equal(DuplicateKind.Exact, exact.Kind);
        Assert.Contains(exact.Members, member => member.SourceSite == "church-a.example");
        Assert.Contains(exact.Members, member => member.SourceSite == "church-b.example");
        Assert.Contains(exact.Members, member => member.SourceRelativePath == "sermon/a.html");
        Assert.Contains(exact.Members, member => member.SourceRelativePath == "sermon/b.html");
    }

    [Fact]
    public void NearDuplicateReportsScoreAndPreservesMembers()
    {
        var one = Candidate("one.example", "one.html",
            RepeatWords("The revised historical article explains an old congregation tradition", 20));
        var two = Candidate("two.example", "two.html",
            RepeatWords("The revised historical article explains an old congregation tradition", 19) +
            " With a later correction.");

        var result = _detector.Detect(new[] { one, two }, 0.75);

        Assert.NotEmpty(result.Groups);
        var near = Assert.Single(result.Groups);
        Assert.Equal(DuplicateKind.Near, near.Kind);
        Assert.True(near.Members.All(member => member.Similarity >= 0.75));
    }

    [Fact]
    public void NearThresholdIsConfigurableAndDeterministic()
    {
        var one = Candidate("site.example", "one.html", RepeatWords("alpha beta gamma delta epszilon", 8));
        var two = Candidate("site.example", "two.html", RepeatWords("alpha beta gamma delta epszilon revised", 8));

        var strict = _detector.Detect(new[] { one, two }, 0.99);
        var broad = _detector.Detect(new[] { one, two }, 0.70);
        var repeated = _detector.Detect(new[] { two, one }, 0.70);

        Assert.True(strict.Groups.Count <= broad.Groups.Count);
        Assert.Equal(
            repeated.Groups.Select(group => group.GroupId),
            broad.Groups.Select(group => group.GroupId));
    }

    [Fact]
    public void ResultsDoNotDeleteOrMergeCandidates()
    {
        var candidates = new[]
        {
            Candidate("one.example", "one.html", RepeatWords("identical article body", 30)),
            Candidate("two.example", "two.html", RepeatWords("identical article body", 30))
        };

        var result = _detector.Detect(candidates);

        Assert.Equal(2, result.Groups.Single().Members.Count);
        Assert.Equal(2, candidates.Length);
    }

    [Fact]
    public void LargeCandidateSetProducesBoundedDeterministicNearGroups()
    {
        var candidates = Enumerable.Range(0, 400)
            .Select(index => Candidate(
                "site.example",
                $"page-{index:D4}.html",
                RepeatWords($"same historical subject number {index % 3}", 20)))
            .ToArray();

        var first = _detector.Detect(candidates, 0.99);
        var repeated = _detector.Detect(candidates.Reverse().ToArray(), 0.99);

        Assert.Equal(first.Groups.Count, repeated.Groups.Count);
        Assert.Equal(
            first.Groups.Select(group => group.GroupId),
            repeated.Groups.Select(group => group.GroupId));
    }

    [Fact]
    public void InvalidThresholdIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _detector.Detect(Array.Empty<DuplicateDocumentCandidate>(), 1.20));
    }

    private static DuplicateDocumentCandidate Candidate(
        string sourceSite,
        string sourcePath,
        string content) =>
        new(sourceSite, sourcePath, content, sourcePath.Replace('/', '-') + ".md");

    private static string RepeatWords(string words, int count) =>
        string.Join(" ", Enumerable.Repeat(words, count));
}
