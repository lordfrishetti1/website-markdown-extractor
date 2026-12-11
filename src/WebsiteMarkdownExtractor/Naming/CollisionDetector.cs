using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace WebsiteMarkdownExtractor.Naming;

/// <summary>
/// Detects filename collisions within a website's pages.
/// </summary>
public class CollisionDetector
{
    /// <summary>
    /// Detects collisions among page naming entries.
    /// </summary>
    /// <remarks>
    /// Two filenames collide if they would result in the same final Markdown filename.
    /// This includes:
    /// - Identical sanitized titles
    /// - Case-only differences (case-insensitive match)
    /// - Unicode normalization differences
    /// </remarks>
    /// <param name="entries">Page naming entries to analyze.</param>
    /// <returns>List of collision groups (empty if no collisions).</returns>
    public List<CollisionGroup> DetectCollisions(IEnumerable<PageNamingEntry> entries)
    {
        var entryList = entries.ToList();
        
        // Group by normalized filename for collision detection
        // Use case-insensitive, NFC-normalized comparison
        var collisionGroups = new Dictionary<string, List<PageNamingEntry>>();

        foreach (var entry in entryList)
        {
            var normalized = NormalizeForCollisionDetection(entry.SanitizedBaseName);
            if (!collisionGroups.ContainsKey(normalized))
            {
                collisionGroups[normalized] = new List<PageNamingEntry>();
            }
            collisionGroups[normalized].Add(entry);
        }

        // Create CollisionGroup objects for groups with more than one entry
        var result = new List<CollisionGroup>();
        var groupCounter = 0;

        foreach (var (normalized, groupEntries) in collisionGroups)
        {
            if (groupEntries.Count > 1)
            {
                // Sort entries deterministically for processing order
                var sortedEntries = groupEntries
                    .OrderBy(e => e.SourceSite, StringComparer.Ordinal)
                    .ThenBy(e => e.SourceHtml, StringComparer.Ordinal)
                    .ToList();

                var reason = IdentifyCollisionReason(sortedEntries);

                var group = new CollisionGroup
                {
                    GroupId = $"collision_{groupCounter++}",
                    Entries = sortedEntries.AsReadOnly(),
                    SharedFileName = normalized,
                    IsNewCollision = true,
                    Reason = reason
                };

                result.Add(group);

                // Mark entries with collision group info
                foreach (var entry in sortedEntries)
                {
                    entry.CollisionGroupId = group.GroupId;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Normalizes a filename for collision detection purposes.
    /// Uses NFC normalization and case-insensitive comparison.
    /// </summary>
    private static string NormalizeForCollisionDetection(string filename)
    {
        // NFC normalization
        var nfc = filename.Normalize(NormalizationForm.FormC);
        
        // Case-insensitive (lowercase for comparison)
        return nfc.ToLowerInvariant();
    }

    /// <summary>
    /// Identifies the reason why entries collided.
    /// </summary>
    private static string IdentifyCollisionReason(IReadOnlyList<PageNamingEntry> entries)
    {
        if (entries.Count < 2)
            return "";

        var reasons = new List<string>();

        // Check for identical titles
        if (entries.Select(e => e.Title).Distinct(StringComparer.Ordinal).Count() == 1)
        {
            reasons.Add("identical titles");
        }

        // Check for case-only differences
        var distinctByCase = entries.Select(e => e.SanitizedBaseName).Distinct(StringComparer.Ordinal).Count();
        if (distinctByCase < entries.Count && distinctByCase > 1)
        {
            reasons.Add("case-only differences");
        }

        // Check for Unicode normalization differences
        var caseInsensitiveDistinct = entries
            .Select(e => NormalizeForCollisionDetection(e.SanitizedBaseName))
            .Distinct(StringComparer.Ordinal)
            .Count();
        if (caseInsensitiveDistinct < entries.Count && caseInsensitiveDistinct > 1)
        {
            reasons.Add("Unicode normalization differences");
        }

        // If all entries have identical sanitized names
        if (entries.Select(e => e.SanitizedBaseName).Distinct(StringComparer.Ordinal).Count() == 1)
        {
            reasons.Clear();
            reasons.Add("identical sanitized filenames");
        }

        return reasons.Count > 0 ? string.Join("; ", reasons) : "collision detected";
    }

    /// <summary>
    /// Extracts meaningful path components from a source HTML path.
    /// </summary>
    /// <remarks>
    /// Meaningful components are directory names or the base filename.
    /// Filtered to exclude overly generic terms like "index", "default", etc.
    /// </remarks>
    public List<MeaningfulPathComponent> ExtractMeaningfulPathComponents(string sourceHtmlPath)
    {
        var components = new List<MeaningfulPathComponent>();

        // Split by forward or backward slashes
        var parts = sourceHtmlPath
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
            return components;

        // Work backwards from filename, excluding the final .html
        var filename = parts[^1];
        var filenameWithoutExt = System.IO.Path.GetFileNameWithoutExtension(filename);

        // Start from the filename (depth 0) and work backwards
        for (int i = parts.Length - 1; i >= 0; i--)
        {
            var part = parts[i];
            var depth = parts.Length - 1 - i;

            // Skip generic/overly-common directory names
            if (IsGenericPathComponent(part))
                continue;

            // For the filename, use the name without extension
            var componentText = i == parts.Length - 1 ? filenameWithoutExt : part;

            if (string.IsNullOrWhiteSpace(componentText) || componentText.Length == 0)
                continue;

            var isNumeric = int.TryParse(componentText, out _);

            components.Add(new MeaningfulPathComponent
            {
                Component = componentText,
                DepthFromEnd = depth,
                IsNumeric = isNumeric
            });

            // Don't extract too many components
            if (components.Count >= 10)
                break;
        }

        return components;
    }

    /// <summary>
    /// Determines if a path component is too generic to be meaningful for disambiguation.
    /// </summary>
    private static bool IsGenericPathComponent(string component)
    {
        // Case-insensitive comparison
        var lower = component.ToLowerInvariant();

        // Common generic directory names to skip
        var genericTerms = new[]
        {
            "index", "default", "home", "www", "public", "static",
            "assets", "files", "content", "data", "archive", "old",
            "temp", "tmp", "cache", "output", "build", "dist",
            "src", "source", "site", "web", "html", "pages"
        };

        return genericTerms.Contains(lower);
    }

    /// <summary>
    /// Computes a deterministic suffix based on source identity.
    /// </summary>
    /// <remarks>
    /// Uses a hash of "source_site + source_html" to create a short, stable suffix.
    /// The suffix is never random, timestamp-based, or processing-order dependent.
    /// </remarks>
    public string ComputeDeterministicSuffix(string sourceSite, string sourceHtml)
    {
        // Normalize the identity: source_site + source_html
        var identity = $"{sourceSite}|{sourceHtml}";

        // Use SHA-256 to get a stable hash
        using (var sha = System.Security.Cryptography.SHA256.Create())
        {
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(identity));
            
            // Take first 4 bytes and convert to hex (8 characters)
            var suffix = BitConverter.ToString(hash, 0, 4)
                .Replace("-", "")
                .ToLowerInvariant();

            return suffix;
        }
    }
}
