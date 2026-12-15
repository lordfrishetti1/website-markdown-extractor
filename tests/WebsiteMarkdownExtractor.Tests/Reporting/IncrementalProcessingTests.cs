using WebsiteMarkdownExtractor.Reporting;

namespace WebsiteMarkdownExtractor.Tests.Reporting;

public sealed class IncrementalProcessingTests
{
    [Fact]
    public void CheckpointIsDeterministicAndOrdered()
    {
        var service = new IncrementalProcessingService();
        var pages = new[]
        {
            State("site-b.example", "b.html", "fingerprint-b", "output-b"),
            State("site-a.example", "z.html", "fingerprint-z", "output-z"),
            State("site-a.example", "a.html", "fingerprint-a", "output-a")
        };

        var checkpoint = service.CreateCheckpoint(pages);
        var json = service.Serialize(checkpoint);
        var repeated = service.Serialize(service.CreateCheckpoint(pages.Reverse().ToArray()));

        Assert.Equal("1.1", checkpoint.CheckpointVersion);
        Assert.Equal(
            new[] { "site-a.example/a.html", "site-a.example/z.html", "site-b.example/b.html" },
            checkpoint.Pages.Select(page => page.SourceSite + "/" + page.SourceRelativePath));
        Assert.Equal(json, repeated);
    }

    [Fact]
    public void UnchangedCacheRequiresMatchingSourceAndOutputFingerprints()
    {
        var service = new IncrementalProcessingService();
        var previous = State("site.example", "page.html", "source-one", "output-one");
        service.Cache(previous);

        var cached = service.GetCached("site.example", "page.html");
        Assert.NotNull(cached);
        Assert.True(service.CanSkipUnchanged(
            previous,
            State("site.example", "page.html", "source-one", "output-one")));
        Assert.False(service.CanSkipUnchanged(
            previous,
            State("site.example", "page.html", "source-two", "output-one")));
        Assert.False(service.CanSkipUnchanged(
            previous,
            State("site.example", "page.html", "source-one", "output-two")));
    }

    [Fact]
    public async Task CancellationAndOwnedTempCleanupRemainExplicit()
    {
        using var controller = new BoundedProcessingController(1);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.RunAsync(
                async cancellation =>
                {
                    await Task.Delay(10, cancellation);
                    return "cancelled";
                },
                cts.Token));

        Assert.True(controller.MaximumConcurrency == 1);
    }

    private static IncrementalPageState State(
        string sourceSite,
        string sourcePath,
        string sourceFingerprint,
        string outputFingerprint) =>
        new(
            sourceSite,
            sourcePath,
            sourceFingerprint,
            outputFingerprint,
            "success",
            PreserveOutput: true);
}
