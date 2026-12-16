using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace WebsiteMarkdownExtractor.Review;

public sealed class ReviewStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _directory;
    private readonly Dictionary<string, ReviewRecord> _records;

    public ReviewStorage(string directory)
    {
        _directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(_directory);
        _records = Load();
    }

    public IReadOnlyDictionary<string, ReviewRecord> Records => _records;

    public ReviewRecord? Get(string stableSampleId) =>
        _records.TryGetValue(stableSampleId, out var record) ? record : null;

    public void Save(ReviewRecord record)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(record.StableSampleId);
        record.ReviewTimestamp = DateTimeOffset.UtcNow;
        _records[record.StableSampleId] = record;

        var file = Path.Combine(
            _directory,
            "review-" + SanitizeFileName(record.StableSampleId) + ".json");
        var temp = file + ".tmp-" + Guid.NewGuid().ToString("N");
        var json = JsonSerializer.Serialize(record, JsonOptions);
        File.WriteAllText(temp, json, new UTF8Encoding(false));
        File.Move(temp, file, overwrite: true);
    }

    public static string StableId(ReviewManifestRow row)
    {
        var bytes = Encoding.UTF8.GetBytes(
            $"{row.SourcePath}|{row.SourceHash}|{row.Split}");
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    private Dictionary<string, ReviewRecord> Load()
    {
        var result = new Dictionary<string, ReviewRecord>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(_directory, "review-*.json"))
        {
            try
            {
                var record = JsonSerializer.Deserialize<ReviewRecord>(
                    File.ReadAllText(file), JsonOptions);
                if (!string.IsNullOrWhiteSpace(record?.StableSampleId))
                    result[record.StableSampleId] = record;
            }
            catch (JsonException)
            {
            }
        }
        return result;
    }

    private static string SanitizeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = value.Select(character =>
            invalid.Contains(character) ? '_' : character).ToArray();
        return new string(chars);
    }
}
