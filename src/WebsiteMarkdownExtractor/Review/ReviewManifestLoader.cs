using System.Text.Json;

namespace WebsiteMarkdownExtractor.Review;

public static class ReviewManifestLoader
{
    public static ReviewManifest Load(string path)
    {
        var json = File.ReadAllText(path);
        var manifest = JsonSerializer.Deserialize<ReviewManifest>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

        if (manifest is null)
            throw new InvalidDataException("The calibration manifest is invalid.");
        if (manifest.ManifestVersion != "confidence-calibration-v1")
            throw new InvalidDataException(
                $"Unsupported calibration manifest version: {manifest.ManifestVersion}");
        if (manifest.Rows.Count != manifest.TargetRows)
            throw new InvalidDataException(
                $"Manifest target rows={manifest.TargetRows}, but rows={manifest.Rows.Count}.");
        if (manifest.Rows.Any(row => string.IsNullOrWhiteSpace(row.SourceHash)))
            throw new InvalidDataException("Every manifest row requires a source hash.");

        var ids = manifest.Rows
            .Select(ReviewStorage.StableId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (ids.Count != manifest.Rows.Count)
            throw new InvalidDataException("Manifest sample IDs are not unique.");

        return manifest;
    }
}
