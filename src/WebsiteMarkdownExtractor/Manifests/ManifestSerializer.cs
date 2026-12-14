using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebsiteMarkdownExtractor.Manifests;

/// <summary>
/// Custom JSON serialization context for manifests with consistent formatting.
/// </summary>
[JsonSerializable(typeof(PerSiteManifest))]
[JsonSerializable(typeof(CollectionManifest))]
[JsonSerializable(typeof(PerSiteManifestPageEntry))]
[JsonSerializable(typeof(CollectionManifestWebsiteEntry))]
[JsonSerializable(typeof(ManifestDiscoveryEvidence))]
[JsonSerializable(typeof(ProcessingStatus))]
public partial class ManifestJsonSerializerContext : JsonSerializerContext
{
}

/// <summary>
/// Serializes and deserializes manifest objects to/from JSON.
/// </summary>
public static class ManifestSerializer
{
    private static readonly JsonSerializerOptions DefaultOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)
        }
    };

    /// <summary>
    /// Serializes a per-website manifest to JSON string.
    /// </summary>
    public static string SerializePerSiteManifest(PerSiteManifest manifest)
    {
        if (manifest == null) throw new ArgumentNullException(nameof(manifest));
        return JsonSerializer.Serialize(manifest, DefaultOptions);
    }

    /// <summary>
    /// Deserializes a per-website manifest from JSON string.
    /// </summary>
    public static PerSiteManifest? DeserializePerSiteManifest(string json)
    {
        if (string.IsNullOrEmpty(json)) throw new ArgumentException("JSON is required", nameof(json));
        return JsonSerializer.Deserialize<PerSiteManifest>(json, DefaultOptions);
    }

    /// <summary>
    /// Serializes a collection manifest to JSON string.
    /// </summary>
    public static string SerializeCollectionManifest(CollectionManifest manifest)
    {
        if (manifest == null) throw new ArgumentNullException(nameof(manifest));
        return JsonSerializer.Serialize(manifest, DefaultOptions);
    }

    /// <summary>
    /// Deserializes a collection manifest from JSON string.
    /// </summary>
    public static CollectionManifest? DeserializeCollectionManifest(string json)
    {
        if (string.IsNullOrEmpty(json)) throw new ArgumentException("JSON is required", nameof(json));
        return JsonSerializer.Deserialize<CollectionManifest>(json, DefaultOptions);
    }

    /// <summary>
    /// Gets the JSON serializer options used by this serializer.
    /// </summary>
    public static JsonSerializerOptions GetDefaultOptions() => DefaultOptions;
}
