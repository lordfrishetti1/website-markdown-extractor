using System;
using System.Collections.Generic;
using System.Linq;

namespace WebsiteMarkdownExtractor.Naming;

/// <summary>
/// Plans and validates complete filename assignments for all pages in a website.
/// </summary>
/// <remarks>
/// The naming plan is computed before writing any output to ensure:
/// - Directory traversal order doesn't affect filename assignment
/// - Thread order doesn't affect naming
/// - Collision resolution is deterministic and reproducible
/// - Established names from prior runs are preserved
/// </remarks>
public class NamingPlanner
{
    private readonly CollisionDetector _detector;
    private readonly CollisionResolver _resolver;

    public NamingPlanner(CollisionDetector detector, CollisionResolver resolver)
    {
        _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    }

    /// <summary>
    /// Creates a complete naming plan for all pages in a website.
    /// </summary>
    /// <param name="sourceSite">Source website identifier.</param>
    /// <param name="entries">Page entries that need filename assignment.</param>
    /// <param name="establishedNames">Dictionary mapping sourceHtml to established filenames from prior manifests.</param>
    /// <returns>Complete naming plan with collision resolution applied.</returns>
    public NamingPlan CreateNamingPlan(
        string sourceSite,
        IEnumerable<PageNamingEntry> entries,
        IDictionary<string, string>? establishedNames = null)
    {
        var entryList = entries.ToList();

        // Sort deterministically: source site (already same), then source HTML
        var sortedEntries = entryList
            .OrderBy(e => e.SourceSite, StringComparer.Ordinal)
            .ThenBy(e => e.SourceHtml, StringComparer.Ordinal)
            .ToList();

        // Apply established names if provided
        if (establishedNames != null)
        {
            foreach (var entry in sortedEntries)
            {
                if (establishedNames.TryGetValue(entry.SourceHtml, out var established))
                {
                    entry.HasEstablishedName = true;
                    entry.EstablishedBaseName = FilenameSanitizer.RemoveMarkdownExtension(established);
                }
            }
        }

        // Detect collisions
        var collisionGroups = _detector.DetectCollisions(sortedEntries);

        // Resolve each collision group
        foreach (var group in collisionGroups)
        {
            _resolver.ResolveCollisionGroup(group);
        }

        // Assign filenames to non-colliding entries
        var claimedNames = new HashSet<string>(StringComparer.Ordinal);
        
        // First, collect all claimed names from established entries
        foreach (var entry in sortedEntries.Where(e => e.HasEstablishedName && !string.IsNullOrEmpty(e.FinalBaseName)))
        {
            claimedNames.Add(entry.FinalBaseName!);
        }

        // Then collect names from resolved collision groups
        foreach (var entry in sortedEntries.Where(e => e.CollisionGroupId != null && !string.IsNullOrEmpty(e.FinalBaseName)))
        {
            claimedNames.Add(entry.FinalBaseName!);
        }

        // Assign names to remaining entries
        foreach (var entry in sortedEntries.Where(e => e.FinalBaseName == null))
        {
            if (!claimedNames.Contains(entry.SanitizedBaseName))
            {
                entry.FinalBaseName = entry.SanitizedBaseName;
                entry.ResolutionMethod = CollisionResolutionMethod.CleanTitle;
                entry.UsedDisambiguationComponents = Array.Empty<string>();
                claimedNames.Add(entry.SanitizedBaseName);
            }
            else
            {
                // This shouldn't happen if collision detection is working, but handle it gracefully
                var suffix = _detector.ComputeDeterministicSuffix(entry.SourceSite, entry.SourceHtml);
                entry.FinalBaseName = $"{entry.SanitizedBaseName} - {suffix}";
                entry.ResolutionMethod = CollisionResolutionMethod.DeterministicSuffix;
                entry.DeterministicSuffix = suffix;
                entry.UsedDisambiguationComponents = new[] { $"suffix:{suffix}" }.ToList().AsReadOnly();
                claimedNames.Add(entry.FinalBaseName);
            }
        }

        foreach (var entry in sortedEntries)
        {
            if (!string.IsNullOrWhiteSpace(entry.EstablishedBaseName))
            {
                entry.EstablishedBaseName =
                    FilenameSanitizer.RemoveMarkdownExtension(entry.EstablishedBaseName);
            }
            if (!string.IsNullOrWhiteSpace(entry.FinalBaseName))
            {
                entry.FinalBaseName =
                    FilenameSanitizer.RemoveMarkdownExtension(entry.FinalBaseName);
            }
        }

        // Create and validate the plan
        var plan = new NamingPlan
        {
            SourceSite = sourceSite,
            AllEntries = sortedEntries.AsReadOnly(),
            CollisionGroups = collisionGroups.AsReadOnly(),
            IsValid = true,
            ValidationErrors = Array.Empty<string>()
        };

        ValidatePlan(plan);
        return plan;
    }

    /// <summary>
    /// Validates a naming plan for consistency and correctness.
    /// </summary>
    private void ValidatePlan(NamingPlan plan)
    {
        var errors = new List<string>();

        // Check 1: All entries have final names
        var unnamedEntries = plan.AllEntries.Where(e => string.IsNullOrEmpty(e.FinalBaseName)).ToList();
        if (unnamedEntries.Count > 0)
        {
            errors.Add($"Found {unnamedEntries.Count} entries without final filenames");
        }

        // Check 2: No duplicate final names
        var finalNames = plan.AllEntries
            .Where(e => !string.IsNullOrEmpty(e.FinalBaseName))
            .Select(e => e.FinalBaseName)
            .ToList();
        var duplicateNames = finalNames
            .GroupBy(name => name, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .ToList();
        if (duplicateNames.Count > 0)
        {
            foreach (var dup in duplicateNames)
            {
                errors.Add($"Duplicate final filename: {dup.Key}");
            }
        }

        // Check 3: All collision group entries have resolution methods
        foreach (var group in plan.CollisionGroups)
        {
            var unresolved = group.Entries.Where(e => e.ResolutionMethod == null).ToList();
            if (unresolved.Count > 0)
            {
                errors.Add($"Collision group {group.GroupId} has {unresolved.Count} unresolved entries");
            }
        }

        // Check 4: Established names are preserved when possible
        foreach (var entry in plan.AllEntries.Where(e => e.HasEstablishedName))
        {
            if (entry.FinalBaseName != entry.EstablishedBaseName)
            {
                // This is allowed only if it was necessary to avoid a collision or if the
                // established name is claimed by another entry
                var claimsEstablished = plan.AllEntries
                    .Where(e => e.SourceHtml != entry.SourceHtml && e.FinalBaseName == entry.EstablishedBaseName)
                    .ToList();
                
                if (claimsEstablished.Count == 0)
                {
                    // Established name wasn't preserved and isn't claimed—this is an error
                    errors.Add($"Established name '{entry.EstablishedBaseName}' for {entry.SourceHtml} was not preserved");
                }
            }
        }

        if (errors.Count > 0)
        {
            plan.IsValid = false;
            plan.ValidationErrors = errors.AsReadOnly();
        }
    }

    /// <summary>
    /// Checks whether two entries would have the same final filename.
    /// </summary>
    public bool WouldNameCollide(PageNamingEntry entry1, PageNamingEntry entry2)
    {
        return _resolver.WouldCollide(entry1.SanitizedBaseName, entry2.SanitizedBaseName);
    }

    /// <summary>
    /// Gets all entries that share the same sanitized filename.
    /// </summary>
    public List<PageNamingEntry> GetEntriesWithSameName(
        IEnumerable<PageNamingEntry> entries,
        string sanitizedBaseName)
    {
        return entries
            .Where(e => _resolver.WouldCollide(e.SanitizedBaseName, sanitizedBaseName))
            .ToList();
    }
}
