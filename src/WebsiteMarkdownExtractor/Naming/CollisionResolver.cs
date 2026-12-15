using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace WebsiteMarkdownExtractor.Naming;

/// <summary>
/// Resolves filename collisions deterministically using the specification strategy.
/// </summary>
public class CollisionResolver
{
    private readonly CollisionDetector _detector;
    private readonly FilenameSanitizer _sanitizer;

    public CollisionResolver(CollisionDetector detector, FilenameSanitizer sanitizer)
    {
        _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        _sanitizer = sanitizer ?? throw new ArgumentNullException(nameof(sanitizer));
    }

    /// <summary>
    /// Resolves collisions in a collision group, assigning final filenames deterministically.
    /// </summary>
    /// <remarks>
    /// Uses this resolution order:
    /// 1. Retain an established safe filename from the manifest
    /// 2. Use the clean title filename when unclaimed
    /// 3. Add the nearest meaningful parent directory or route component
    /// 4. Continue outward through meaningful path components as needed
    /// 5. Add a meaningful original source filename component when useful
    /// 6. As the final fallback, append a short stable suffix derived from source identity
    /// </remarks>
    public void ResolveCollisionGroup(CollisionGroup group)
    {
        var entries = group.Entries.ToList();
        foreach (var entry in entries)
        {
            entry.SanitizedBaseName = FilenameSanitizer.RemoveMarkdownExtension(entry.SanitizedBaseName);
            if (!string.IsNullOrWhiteSpace(entry.EstablishedBaseName))
            {
                entry.EstablishedBaseName =
                    FilenameSanitizer.RemoveMarkdownExtension(entry.EstablishedBaseName);
            }
        }

        // Sort entries deterministically: by source site, then by source HTML path
        // This ensures consistent processing order regardless of initial order
        var sortedEntries = entries
            .OrderBy(e => e.SourceSite, StringComparer.Ordinal)
            .ThenBy(e => e.SourceHtml, StringComparer.Ordinal)
            .ToList();

        // Track which names have been claimed during resolution
        var claimedNames = new HashSet<string>(StringComparer.Ordinal);

        // Step 1: Process entries with established names (maintain stability)
        foreach (var entry in sortedEntries.Where(e => e.HasEstablishedName))
        {
            if (!string.IsNullOrEmpty(entry.EstablishedBaseName))
            {
                entry.FinalBaseName = FilenameSanitizer.RemoveMarkdownExtension(entry.EstablishedBaseName);
                entry.ResolutionMethod = CollisionResolutionMethod.EstablishedName;
                claimedNames.Add(entry.EstablishedBaseName);
                // Also claim the sanitized base name so other entries know this entry is "taken"
                claimedNames.Add(entry.SanitizedBaseName);
            }
        }

        // Step 2: Process remaining entries using the resolution strategy
        foreach (var entry in sortedEntries.Where(e => !e.HasEstablishedName))
        {
            var resolvedName = ResolveEntry(entry, claimedNames);
            entry.FinalBaseName = resolvedName;
            claimedNames.Add(resolvedName);
            claimedNames.Add(entry.SanitizedBaseName);  // Claim sanitized name so others know
        }
    }

    /// <summary>
    /// Resolves a single entry's filename using the resolution strategy.
    /// </summary>
    private string ResolveEntry(PageNamingEntry entry, HashSet<string> claimedNames)
    {
        // Step 2: Try the clean title filename if not claimed
        if (!claimedNames.Contains(entry.SanitizedBaseName))
        {
            entry.ResolutionMethod = CollisionResolutionMethod.CleanTitle;
            entry.UsedDisambiguationComponents = Array.Empty<string>();
            return entry.SanitizedBaseName;
        }

        // Extract meaningful path components for disambiguation
        // Use provided components if available, otherwise extract them
        List<MeaningfulPathComponent> pathComponents;
        if (entry.MeaningfulPathComponents.Count > 0)
        {
            // Convert string components to MeaningfulPathComponent objects
            pathComponents = entry.MeaningfulPathComponents
                .Select((comp, idx) => new MeaningfulPathComponent
                {
                    Component = comp,
                    DepthFromEnd = idx,
                    IsNumeric = int.TryParse(comp, out _)
                })
                .ToList();
        }
        else
        {
            pathComponents = _detector.ExtractMeaningfulPathComponents(entry.SourceHtml);
        }

        // Step 3-5: Try adding meaningful path components progressively
        for (int componentCount = 1; componentCount <= pathComponents.Count; componentCount++)
        {
            // Take components from the end (closest to filename) first
            var componentsToUse = pathComponents
                .OrderBy(c => c.DepthFromEnd)
                .Take(componentCount)
                .OrderBy(c => c.DepthFromEnd)  // Maintain order: closest first
                .ToList();

            var candidate = BuildDisambiguatedName(entry.SanitizedBaseName, componentsToUse);

            if (!claimedNames.Contains(candidate))
            {
                entry.ResolutionMethod = componentCount == 1
                    ? CollisionResolutionMethod.MeaningfulParent
                    : CollisionResolutionMethod.MeaningfulPath;
                entry.UsedDisambiguationComponents = componentsToUse
                    .Select(c => c.Component)
                    .ToList()
                    .AsReadOnly();
                return candidate;
            }
        }

        // Step 5: Try adding original source filename component (if different from title)
        var sourceFilename = System.IO.Path.GetFileNameWithoutExtension(entry.SourceHtml);
        if (!string.IsNullOrEmpty(sourceFilename) &&
            !sourceFilename.Equals(entry.SanitizedBaseName, StringComparison.Ordinal) &&
            !pathComponents.Any(c => c.Component.Equals(sourceFilename, StringComparison.Ordinal)))
        {
            var sourceBaseName = FilenameSanitizer.RemoveMarkdownExtension(
                _sanitizer.SanitizeFilename(sourceFilename));
            var withSourceFilename =
                FilenameSanitizer.RemoveMarkdownExtension(
                    $"{entry.SanitizedBaseName} - {sourceBaseName}");
            if (!claimedNames.Contains(withSourceFilename))
            {
                entry.ResolutionMethod = CollisionResolutionMethod.SourceFilename;
                entry.UsedDisambiguationComponents = new[] { sourceFilename }.ToList().AsReadOnly();
                return withSourceFilename;
            }
        }

        // Step 6: Final fallback - append deterministic suffix from source identity
        var suffix = _detector.ComputeDeterministicSuffix(entry.SourceSite, entry.SourceHtml);
        var suffixedName = FilenameSanitizer.RemoveMarkdownExtension(
            $"{entry.SanitizedBaseName} - {suffix}");
        
        entry.ResolutionMethod = CollisionResolutionMethod.DeterministicSuffix;
        entry.DeterministicSuffix = suffix;
        entry.UsedDisambiguationComponents = new[] { $"suffix:{suffix}" }.ToList().AsReadOnly();

        return suffixedName;
    }

    /// <summary>
    /// Builds a disambiguated filename by combining the base name with meaningful path components.
    /// </summary>
    private string BuildDisambiguatedName(string baseName, List<MeaningfulPathComponent> components)
    {
        if (components.Count == 0)
            return baseName;

        // Order components: closest to filename first (smallest DepthFromEnd first)
        var orderedComponents = components
            .OrderBy(c => c.DepthFromEnd)
            .Select(c => c.Component);

        var parts = new List<string> { baseName };
        parts.AddRange(orderedComponents);

        var combined = string.Join(" - ", parts);

        // Sanitize the combined name to ensure it's still valid
        return FilenameSanitizer.RemoveMarkdownExtension(
            _sanitizer.SanitizeFilename(combined));
    }

    /// <summary>
    /// Checks if two filenames would collide based on case-insensitive and Unicode-normalized comparison.
    /// </summary>
    public bool WouldCollide(string filename1, string filename2)
    {
        var normalized1 = filename1.Normalize(NormalizationForm.FormC).ToLowerInvariant();
        var normalized2 = filename2.Normalize(NormalizationForm.FormC).ToLowerInvariant();
        return normalized1.Equals(normalized2, StringComparison.Ordinal);
    }
}
