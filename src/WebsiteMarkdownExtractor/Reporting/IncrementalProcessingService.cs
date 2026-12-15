using System.Text.Json;

namespace WebsiteMarkdownExtractor.Reporting;

public sealed class IncrementalProcessingService
{
    private readonly Dictionary<string, IncrementalPageState> _unchangedCache = new(
        StringComparer.OrdinalIgnoreCase);

    public void Cache(IncrementalPageState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _unchangedCache[
            state.SourceSite + "\n" + state.SourceRelativePath] = state;
    }

    public IncrementalPageState? GetCached(
        string sourceSite,
        string sourceRelativePath)
    {
        _unchangedCache.TryGetValue(
            sourceSite + "\n" + sourceRelativePath,
            out var state);
        return state;
    }
    public IncrementalProcessingCheckpoint CreateCheckpoint(
        IReadOnlyList<IncrementalPageState> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        return new IncrementalProcessingCheckpoint
        {
            CheckpointVersion = "1.1",
            Pages = pages
                .OrderBy(page => page.SourceSite, StringComparer.OrdinalIgnoreCase)
                .ThenBy(page => page.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                .ToArray()
        };
    }

    public string Serialize(IncrementalProcessingCheckpoint checkpoint)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        return JsonSerializer.Serialize(checkpoint, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        });
    }

    public bool CanSkipUnchanged(
        IncrementalPageState previous,
        IncrementalPageState current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        return previous.PreserveOutput &&
               previous.Status == "success" &&
               string.Equals(
                   previous.SourceSite,
                   current.SourceSite,
                   StringComparison.OrdinalIgnoreCase) &&
               string.Equals(
                   previous.SourceRelativePath,
                   current.SourceRelativePath,
                   StringComparison.OrdinalIgnoreCase) &&
               string.Equals(
                   previous.SourceFingerprint,
                   current.SourceFingerprint,
                   StringComparison.OrdinalIgnoreCase) &&
               !string.IsNullOrWhiteSpace(previous.OutputFingerprint) &&
               string.Equals(
                   previous.OutputFingerprint,
                   current.OutputFingerprint,
                   StringComparison.OrdinalIgnoreCase);
    }
}
