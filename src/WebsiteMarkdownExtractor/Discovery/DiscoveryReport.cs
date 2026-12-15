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
    public int WebsitesFull { get; set; }
    public int WebsitesPartial { get; set; }
    public int WebsitesWithheld { get; set; }
    public int WebsitesFailed { get; set; }
    public int EligibleHtmlFiles { get; set; }
    public int ExcludedHtmlFiles { get; set; }
    public int WithheldHtmlFiles { get; set; }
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

public sealed record ProcessingOutcome(
    string Mode,
    int PagesWritten = 0,
    int PagesFailed = 0,
    int PagesPlanned = 0);

public sealed class DiscoveryReportExcludedDirectory
{
    public string ParentWebsite { get; set; } = string.Empty;
    public string RelativeDirectory { get; set; } = string.Empty;
    public string PhysicalDirectory { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public int ExcludedHtmlFileCount { get; set; }
    public List<string> ExcludedHtmlFiles { get; set; } = new();
    public bool ExcludedHtmlFilesTruncated { get; set; }
}

public sealed class DiscoveryReportProcessing
{
    public string DiscoveryStatus { get; set; } = DiscoveryReportStatus.Completed;
    public string Mode { get; set; } = "discovery-only";
    public string ExtractionStatus { get; set; } = "not-run";
    public int WebsitesProcessedFully { get; set; }
    public int WebsitesProcessedPartially { get; set; }
    public int WebsitesWithheld { get; set; }
    public int WebsitesFailed { get; set; }
    public int PagesWritten { get; set; }
    public int PagesPlanned { get; set; }
    public int PagesFailed { get; set; }
    public bool ZeroOutput { get; set; }
    public string? ZeroOutputReason { get; set; }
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
    public string Disposition { get; set; } = "full";
    public string? WithheldReason { get; set; }
    public int EligibleHtmlFiles { get; set; }
    public int ExcludedHtmlFiles { get; set; }
    public int WithheldHtmlFiles { get; set; }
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
    public List<DiscoveryReportExcludedDirectory> ExcludedDirectories { get; set; } = new();
    public DiscoveryReportProcessing Processing { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();

    /// <summary>
    /// A report is persisted whenever discovery hit an error, detected a boundary conflict,
    /// left an ambiguity unresolved, excluded or withheld content, or produced no output.
    /// </summary>
    public bool ShouldPersist =>
        Errors.Count > 0 ||
        Conflicts.Count > 0 ||
        ExcludedDirectories.Count > 0 ||
        Processing.ZeroOutput ||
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
    private const int MaximumListedExcludedFiles = 200;

    public static DiscoveryReport Build(
        CollectionDiscoveryResult collection,
        HtmlFileDiscoveryResult? html,
        ProcessingOutcome? outcome = null)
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
                          (inventory.IsWithheld ||
                           (inventory.Diagnostics.Any(item => item.IsError) && inventory.HtmlFiles.Count == 0));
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
                HtmlDiscoverySkipped = skipped,
                Disposition = inventory is null ? "full" : inventory.Disposition.ToString().ToLowerInvariant(),
                WithheldReason = inventory?.WithheldReason,
                EligibleHtmlFiles = inventory is null || inventory.IsWithheld
                    ? 0
                    : inventory.HtmlFiles.Count(file => file.IsReadable),
                ExcludedHtmlFiles = inventory?.ExcludedBoundaries.Sum(item => item.ExcludedHtmlFileCount) ?? 0,
                WithheldHtmlFiles = inventory?.WithheldHtmlFileCount ?? 0
            });

            if (inventory is null)
            {
                continue;
            }

            foreach (var excluded in inventory.ExcludedBoundaries)
            {
                report.ExcludedDirectories.Add(new DiscoveryReportExcludedDirectory
                {
                    ParentWebsite = excluded.ParentWebsite,
                    RelativeDirectory = excluded.RelativeDirectory,
                    PhysicalDirectory = excluded.PhysicalDirectory,
                    Reason = excluded.Reason,
                    ExcludedHtmlFileCount = excluded.ExcludedHtmlFileCount,
                    ExcludedHtmlFiles = excluded.ExcludedHtmlFiles.Take(MaximumListedExcludedFiles).ToList(),
                    ExcludedHtmlFilesTruncated = excluded.ExcludedHtmlFiles.Count > MaximumListedExcludedFiles
                });
            }

            if (inventory.IsWithheld)
            {
                report.HtmlDiscoverySkipped.Add(new DiscoveryReportSkippedWebsite
                {
                    Website = website.Name,
                    RelativeSourceDirectory = website.SourceDirectory,
                    PhysicalSourceDirectory = Physical(root, website.SourceDirectory),
                    Reason = inventory.WithheldReason ?? "Website withheld pending boundary review."
                });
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

        if (html is not null)
        {
            report.Warnings.AddRange(Distinct(html.Websites
                .Where(item => item.IsWithheld)
                .Select(item => $"Website '{item.Website.Name}' withheld: {item.WithheldReason}")));
            report.Warnings.AddRange(Distinct(html.Websites
                .SelectMany(item => item.ExcludedBoundaries)
                .Select(item => $"Excluded '{item.RelativeDirectory}' from '{item.ParentWebsite}': {item.Reason}")));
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
        summary.WebsitesFull = report.FinalWebsites.Count(item => item.Disposition == "full" && !item.HtmlDiscoverySkipped);
        summary.WebsitesPartial = report.FinalWebsites.Count(item => item.Disposition == "partial");
        summary.WebsitesWithheld = report.FinalWebsites.Count(item => item.Disposition == "withheld");
        summary.WebsitesFailed = html?.FailedWebsites.Count ?? 0;
        summary.EligibleHtmlFiles = report.FinalWebsites.Sum(item => item.EligibleHtmlFiles);
        summary.ExcludedHtmlFiles = report.FinalWebsites.Sum(item => item.ExcludedHtmlFiles);
        summary.WithheldHtmlFiles = report.FinalWebsites.Sum(item => item.WithheldHtmlFiles);

        report.Status = DetermineStatus(report, html);
        BuildProcessing(report, html, outcome);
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
        TextWriter standardError,
        ProcessingOutcome? outcome = null)
    {
        var report = Build(collection, html, outcome);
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
        var anySkipped = report.FinalWebsites.Any(item => item.HtmlDiscoverySkipped) ||
                         report.ExcludedDirectories.Count > 0;
        var hasProblem = report.Errors.Count > 0 || summary.UnresolvedCandidateCount > 0 || anySkipped;
        if (!hasProblem)
        {
            return DiscoveryReportStatus.Completed;
        }

        var usable = report.FinalWebsites.Count(item => !item.HtmlDiscoverySkipped && item.Disposition != "withheld" &&
                                                         (!item.Ambiguous || item.Disposition == "partial"));
        if (html is null)
        {
            // Discovery stopped before HTML scanning, so no website can be considered usable.
            return report.Errors.Count > 0 || usable == 0
                ? DiscoveryReportStatus.Failed
                : DiscoveryReportStatus.Partial;
        }

        return usable == 0 ? DiscoveryReportStatus.Failed : DiscoveryReportStatus.Partial;
    }

    private static void BuildProcessing(DiscoveryReport report, HtmlFileDiscoveryResult? html, ProcessingOutcome? outcome)
    {
        var processing = report.Processing;
        var summary = report.Summary;
        processing.DiscoveryStatus = report.Status;
        processing.Mode = outcome?.Mode ?? "discovery-only";
        processing.WebsitesProcessedFully = summary.WebsitesFull;
        processing.WebsitesProcessedPartially = summary.WebsitesPartial;
        processing.WebsitesWithheld = summary.WebsitesWithheld;
        processing.WebsitesFailed = summary.WebsitesFailed;
        processing.PagesWritten = outcome?.PagesWritten ?? 0;
        processing.PagesFailed = outcome?.PagesFailed ?? 0;
        processing.PagesPlanned = outcome?.PagesPlanned ?? 0;

        var processable = html?.ProcessableWebsites.Count ?? 0;
        if (outcome is null)
        {
            processing.ExtractionStatus = "not-run";
            processing.ZeroOutput = html is not null && processable == 0;
            if (processing.ZeroOutput)
            {
                processing.ZeroOutputReason = "No website could be processed: all are withheld or failed discovery.";
            }
            return;
        }

        if (processable == 0)
        {
            processing.ExtractionStatus = "failed";
            processing.ZeroOutput = true;
            processing.ZeroOutputReason = "No website could be processed: all are withheld or failed discovery.";
        }
        else if (summary.WebsitesWithheld > 0 || summary.WebsitesPartial > 0 || summary.WebsitesFailed > 0 ||
                 outcome.PagesFailed > 0)
        {
            processing.ExtractionStatus = "partial";
        }
        else
        {
            processing.ExtractionStatus = "completed";
        }

        if (outcome.Mode == "extract" && outcome.PagesWritten == 0 && processable > 0)
        {
            processing.ZeroOutput = true;
            processing.ZeroOutputReason =
                "No Markdown was written: pages require review, were unchanged, or failed. See conversion reports.";
        }
    }

    public static void WritePartitionSummary(HtmlFileDiscoveryResult html, TextWriter writer)
    {
        var withheld = html.WithheldWebsites;
        var partial = html.ProcessableWebsites.Where(item => item.ExcludedBoundaries.Count > 0).ToArray();
        if (withheld.Count == 0 && partial.Length == 0 && html.FailedWebsites.Count == 0)
        {
            return;
        }

        writer.WriteLine(
            $"Boundary partitioning: {html.ProcessableWebsites.Count} website(s) processable " +
            $"({partial.Length} with excluded nested directories), {withheld.Count} withheld, " +
            $"{html.FailedWebsites.Count} failed.");
        foreach (var site in partial)
        {
            foreach (var excluded in site.ExcludedBoundaries)
            {
                writer.WriteLine(
                    $"  Excluded from '{site.Website.Name}': {excluded.RelativeDirectory} " +
                    $"({excluded.ExcludedHtmlFileCount} HTML file(s)) - unresolved boundary, not processed.");
            }
        }

        foreach (var site in withheld)
        {
            writer.WriteLine(
                $"  Withheld '{site.Website.Name}' ({site.WithheldHtmlFileCount} HTML file(s)): {site.WithheldReason}");
        }
    }

    public static string? DescribeBoundaryExclusion(HtmlFileDiscoveryResult html, string requestedRelativePath)
    {
        var request = requestedRelativePath.Replace('\\', '/').Trim('/');
        foreach (var site in html.WithheldWebsites)
        {
            var dir = site.Website.SourceDirectory.Replace('\\', '/').Trim('/');
            if (dir == "." || request.StartsWith(dir + "/", StringComparison.OrdinalIgnoreCase))
            {
                return $"Page belongs to website '{site.Website.Name}', which is withheld: {site.WithheldReason}";
            }
        }

        foreach (var site in html.ProcessableWebsites)
        {
            foreach (var excluded in site.ExcludedBoundaries)
            {
                var dir = excluded.RelativeDirectory.Replace('\\', '/').Trim('/');
                if (request.StartsWith(dir + "/", StringComparison.OrdinalIgnoreCase))
                {
                    return $"Page is inside excluded directory '{excluded.RelativeDirectory}' of website " +
                           $"'{site.Website.Name}': {excluded.Reason}";
                }
            }
        }

        return null;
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
