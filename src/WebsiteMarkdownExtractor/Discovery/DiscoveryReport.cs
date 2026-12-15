using System.Text.Json;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Discovery;

public static class DiscoveryReportStatus
{
    public const string Completed = "completed";
    public const string Partial = "partial";
    public const string Failed = "failed";
}

public sealed class DiscoveryReportSummary
{
    public int CandidateCount { get; set; }
    public int AcceptedCandidateCount { get; set; }
    public int RejectedCandidateCount { get; set; }
    public int UnresolvedCandidateCount { get; set; }
    public int BoundaryConflictCount { get; set; }
    public int ResolvedConflictCount { get; set; }
    public int UnresolvedConflictCount { get; set; }
    public int WebsiteCount { get; set; }
    public int HtmlFilesDiscovered { get; set; }
}

public sealed class DiscoveryReportCandidate
{
    public string Name { get; set; } = string.Empty;
    public List<string> PhysicalSourceDirectories { get; set; } = new();
    public List<string> RelativeSourceDirectories { get; set; } = new();
    public List<string> DiscoveryMethods { get; set; } = new();
    public List<EvidenceSummaryEntry> Evidence { get; set; } = new();
    public List<string> Hostnames { get; set; } = new();
    public double Confidence { get; set; }
    public bool Ambiguous { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public sealed class DiscoveryReportCandidateRef
{
    public string Name { get; set; } = string.Empty;
    public List<string> PhysicalSourceDirectories { get; set; } = new();
    public List<string> RelativeSourceDirectories { get; set; } = new();
    public List<string> Hostnames { get; set; } = new();
}

public sealed class DiscoveryReportConflict
{
    public DiscoveryReportCandidateRef FirstCandidate { get; set; } = new();
    public DiscoveryReportCandidateRef SecondCandidate { get; set; } = new();
    public string OverlapType { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public bool Resolved { get; set; }
    public string? Resolution { get; set; }
}

public sealed class DiscoveryReportWebsite
{
    public string Name { get; set; } = string.Empty;
    public List<string> PhysicalSourceDirectories { get; set; } = new();
    public List<string> RelativeSourceDirectories { get; set; } = new();
    public List<string> Hostnames { get; set; } = new();
    public string OutputDirectoryName { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public bool Ambiguous { get; set; }
    public bool Provisional { get; set; }
    public int? HtmlFileCount { get; set; }
    public bool HtmlDiscoverySkipped { get; set; }
}

public sealed class DiscoveryReportSkippedWebsite
{
    public string Website { get; set; } = string.Empty;
    public string RelativeSourceDirectory { get; set; } = string.Empty;
    public string PhysicalSourceDirectory { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public sealed class DiscoveryReport
{
    public const string FileName = "discovery-report.json";

    public int SchemaVersion { get; set; } = 1;
    public string Status { get; set; } = DiscoveryReportStatus.Completed;
    public string SourceCollectionRoot { get; set; } = string.Empty;
    public DiscoveryReportSummary Summary { get; set; } = new();
    public List<DiscoveryReportCandidate> Candidates { get; set; } = new();
    public List<DiscoveryReportConflict> Conflicts { get; set; } = new();
    public List<DiscoveryReportWebsite> FinalWebsites { get; set; } = new();
    public List<DiscoveryReportSkippedWebsite> HtmlDiscoverySkipped { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();

    /// <summary>
    /// A report is persisted whenever discovery hit an error, detected a boundary conflict,
    /// or left an ambiguity unresolved.
    /// </summary>
    public bool ShouldPersist =>
        Errors.Count > 0 ||
        Conflicts.Count > 0 ||
        Summary.UnresolvedCandidateCount > 0 ||
        Status != DiscoveryReportStatus.Completed;
}

public static class DiscoveryReportService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private const int MaximumConsoleConflicts = 10;

    public static DiscoveryReport Build(CollectionDiscoveryResult collection, HtmlFileDiscoveryResult? html)
    {
        ArgumentNullException.ThrowIfNull(collection);
        var root = collection.SourceRoot;
        var report = new DiscoveryReport { SourceCollectionRoot = root };

        foreach (var candidate in collection.Trace.Candidates)
        {
            report.Candidates.Add(new DiscoveryReportCandidate
            {
                Name = candidate.Name,
                PhysicalSourceDirectories = candidate.SourceDirectories.Select(dir => Physical(root, dir)).ToList(),
                RelativeSourceDirectories = candidate.SourceDirectories.ToList(),
                DiscoveryMethods = candidate.DiscoveryMethods.ToList(),
                Evidence = candidate.Evidence.ToList(),
                Hostnames = candidate.Hostnames.ToList(),
                Confidence = Math.Round(candidate.Confidence, 3),
                Ambiguous = candidate.IsAmbiguous,
                Status = candidate.Status,
                Reason = candidate.Reason
            });
        }

        foreach (var conflict in collection.Trace.Conflicts)
        {
            report.Conflicts.Add(new DiscoveryReportConflict
            {
                FirstCandidate = ToReference(root, conflict.First),
                SecondCandidate = ToReference(root, conflict.Second),
                OverlapType = conflict.OverlapType,
                Evidence = conflict.Evidence,
                Resolved = conflict.Resolved,
                Resolution = conflict.Resolution
            });
        }

        var inventories = html?.Websites.ToDictionary(item => item.Website, item => item)
                          ?? new Dictionary<DiscoveredWebsite, WebsiteHtmlFileInventory>();
        foreach (var website in collection.Websites)
        {
            inventories.TryGetValue(website, out var inventory);
            var skipped = inventory is not null &&
                          inventory.Diagnostics.Any(item => item.IsError) &&
                          inventory.HtmlFiles.Count == 0;
            report.FinalWebsites.Add(new DiscoveryReportWebsite
            {
                Name = website.Name,
                PhysicalSourceDirectories = website.SourceDirectories.Select(dir => Physical(root, dir)).ToList(),
                RelativeSourceDirectories = website.SourceDirectories.ToList(),
                Hostnames = website.Hostnames.ToList(),
                OutputDirectoryName = website.OutputDirectoryName,
                Confidence = Math.Round(website.Confidence, 3),
                Ambiguous = website.IsAmbiguous,
                Provisional = website.IsProvisional,
                HtmlFileCount = inventory?.HtmlFiles.Count(file => file.IsReadable),
                HtmlDiscoverySkipped = skipped
            });

            if (inventory is null)
            {
                continue;
            }

            foreach (var diagnostic in inventory.Diagnostics.Where(item => item.IsError))
            {
                var unresolvedReason = report.Candidates
                    .FirstOrDefault(candidate =>
                        candidate.Status == CandidateStatus.Unresolved &&
                        candidate.Name == website.Name &&
                        candidate.RelativeSourceDirectories.SequenceEqual(website.SourceDirectories))?.Reason;
                report.HtmlDiscoverySkipped.Add(new DiscoveryReportSkippedWebsite
                {
                    Website = website.Name,
                    RelativeSourceDirectory = website.SourceDirectory,
                    PhysicalSourceDirectory = Physical(root, website.SourceDirectory),
                    Reason = string.IsNullOrWhiteSpace(unresolvedReason)
                        ? diagnostic.Message
                        : $"{diagnostic.Message} Cause: {unresolvedReason}"
                });
            }
        }

        report.Errors.AddRange(Distinct(collection.Diagnostics
            .Where(item => item.IsError)
            .Select(item => item.Message)));
        if (html is not null)
        {
            report.Errors.AddRange(Distinct(html.Diagnostics
                .Where(item => item.IsError)
                .Select(item => item.Message)));
        }

        report.Warnings.AddRange(Distinct(collection.Diagnostics
            .Where(item => !item.IsError &&
                           !item.Message.StartsWith("Discovered website root", StringComparison.Ordinal))
            .Select(item => item.Message)));
        if (collection.Websites.Count == 0 && collection.IsValid)
        {
            report.Warnings.Add("No website roots were established for this source collection.");
        }

        var summary = report.Summary;
        summary.CandidateCount = report.Candidates.Count;
        summary.AcceptedCandidateCount = report.Candidates.Count(item => item.Status == CandidateStatus.Accepted);
        summary.RejectedCandidateCount = report.Candidates.Count(item => item.Status == CandidateStatus.Rejected);
        summary.UnresolvedCandidateCount = report.Candidates.Count(item => item.Status == CandidateStatus.Unresolved);
        summary.BoundaryConflictCount = report.Conflicts.Count;
        summary.ResolvedConflictCount = report.Conflicts.Count(item => item.Resolved);
        summary.UnresolvedConflictCount = report.Conflicts.Count(item => !item.Resolved);
        summary.WebsiteCount = report.FinalWebsites.Count;
        summary.HtmlFilesDiscovered = report.FinalWebsites.Sum(item => item.HtmlFileCount ?? 0);

        report.Status = DetermineStatus(report, html);
        return report;
    }

    public static string GetReportPath(PathSafetyValidator pathSafety) =>
        Path.Combine(pathSafety.OutputRoot, DiscoveryReport.FileName);

    /// <summary>
    /// Writes the report below the validated output root only. Returns the path on success.
    /// </summary>
    public static string? TryWrite(DiscoveryReport report, PathSafetyValidator pathSafety, TextWriter error)
    {
        try
        {
            var path = GetReportPath(pathSafety);
            new AtomicOutputWriter(pathSafety).WriteUtf8Text(path, JsonSerializer.Serialize(report, JsonOptions));
            return pathSafety.ValidateWriteDestination(path);
        }
        catch (Exception exception) when (
            exception is PathSafetyException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Could not write {DiscoveryReport.FileName}: {exception.Message}");
            return null;
        }
    }

    /// <summary>
    /// Persists the report when warranted and prints one concise summary instead of repeating
    /// identical per-website warnings.
    /// </summary>
    public static DiscoveryReport Publish(
        CollectionDiscoveryResult collection,
        HtmlFileDiscoveryResult? html,
        PathSafetyValidator? pathSafety,
        TextWriter standardOutput,
        TextWriter standardError)
    {
        var report = Build(collection, html);
        if (!report.ShouldPersist)
        {
            return report;
        }

        var reportPath = pathSafety is null ? null : TryWrite(report, pathSafety, standardError);
        WriteSummary(
            report,
            reportPath,
            report.Status == DiscoveryReportStatus.Failed ? standardError : standardOutput);
        return report;
    }

    public static void WriteSummary(DiscoveryReport report, string? reportPath, TextWriter writer)
    {
        var summary = report.Summary;
        writer.WriteLine(
            $"Website discovery {report.Status}: {summary.CandidateCount} candidate(s), " +
            $"{summary.AcceptedCandidateCount} accepted, " +
            $"{summary.UnresolvedCandidateCount} unresolved, " +
            $"{summary.RejectedCandidateCount} merged/absorbed, " +
            $"{summary.BoundaryConflictCount} boundary conflict(s) " +
            $"({summary.ResolvedConflictCount} resolved, {summary.UnresolvedConflictCount} unresolved).");
        writer.WriteLine(
            reportPath is null
                ? "Discovery report: not written (no output directory available)."
                : $"Discovery report: {reportPath}");

        var unresolved = report.Conflicts.Where(item => !item.Resolved).ToArray();
        foreach (var conflict in unresolved.Take(MaximumConsoleConflicts))
        {
            writer.WriteLine(
                $"  Conflict ({conflict.OverlapType}): " +
                $"'{conflict.FirstCandidate.Name}' [{string.Join(", ", conflict.FirstCandidate.PhysicalSourceDirectories)}] " +
                $"overlaps '{conflict.SecondCandidate.Name}' [{string.Join(", ", conflict.SecondCandidate.PhysicalSourceDirectories)}]. " +
                conflict.Evidence);
        }

        if (unresolved.Length > MaximumConsoleConflicts)
        {
            writer.WriteLine($"  ... and {unresolved.Length - MaximumConsoleConflicts} more conflict(s); see the discovery report.");
        }
    }

    public static IEnumerable<string> Distinct(IEnumerable<string> messages) =>
        messages
            .GroupBy(message => message, StringComparer.Ordinal)
            .Select(group => group.Count() == 1 ? group.Key : $"{group.Key} (x{group.Count()})")
            .ToArray();

    private static string DetermineStatus(DiscoveryReport report, HtmlFileDiscoveryResult? html)
    {
        var summary = report.Summary;
        var anySkipped = report.FinalWebsites.Any(item => item.HtmlDiscoverySkipped);
        var hasProblem = report.Errors.Count > 0 || summary.UnresolvedCandidateCount > 0 || anySkipped;
        if (!hasProblem)
        {
            return DiscoveryReportStatus.Completed;
        }

        var usable = report.FinalWebsites.Count(item => !item.HtmlDiscoverySkipped && !item.Ambiguous);
        if (html is null)
        {
            // Discovery stopped before HTML scanning, so no website can be considered usable.
            return report.Errors.Count > 0 || usable == 0
                ? DiscoveryReportStatus.Failed
                : DiscoveryReportStatus.Partial;
        }

        return usable == 0 ? DiscoveryReportStatus.Failed : DiscoveryReportStatus.Partial;
    }

    private static DiscoveryReportCandidateRef ToReference(string root, CandidateReference reference) =>
        new()
        {
            Name = reference.Name,
            PhysicalSourceDirectories = reference.SourceDirectories.Select(dir => Physical(root, dir)).ToList(),
            RelativeSourceDirectories = reference.SourceDirectories.ToList(),
            Hostnames = reference.Hostnames.ToList()
        };

    private static string Physical(string root, string relative) =>
        relative == "."
            ? root
            : Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
}
