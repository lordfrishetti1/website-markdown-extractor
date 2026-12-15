using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class HtmlFileDiscoveryService
{
    private static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public HtmlFileDiscoveryResult Discover(CollectionDiscoveryResult collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        var sourceRoot = collection.SourceRoot;
        if (!TryResolveReadOnlyRoot(sourceRoot, out var canonicalRoot))
        {
            return new HtmlFileDiscoveryResult(
                sourceRoot,
                Array.Empty<WebsiteHtmlFileInventory>(),
                new[]
                {
                    new HtmlFileDiscoveryDiagnostic(
                        null,
                        "The collection source root could not be resolved safely.",
                        IsError: true)
                });
        }

        if (!PathsEqual(Path.GetFullPath(collection.SourceRoot), canonicalRoot))
        {
            return new HtmlFileDiscoveryResult(
                sourceRoot,
                Array.Empty<WebsiteHtmlFileInventory>(),
                new[]
                {
                    new HtmlFileDiscoveryDiagnostic(
                        null,
                        "The collection discovery root could not be verified.",
                        IsError: true)
                });
        }

        var collectionDiagnostics = collection.Diagnostics
            .Where(diagnostic => diagnostic.IsError)
            .Select(diagnostic => new HtmlFileDiscoveryDiagnostic(
                diagnostic.SourceRelativePath,
                diagnostic.Message,
                IsError: true))
            .ToArray();
        if (collectionDiagnostics.Length > 0)
        {
            return new HtmlFileDiscoveryResult(
                canonicalRoot,
                Array.Empty<WebsiteHtmlFileInventory>(),
                collectionDiagnostics);
        }

        var websites = new List<WebsiteHtmlFileInventory>();
        foreach (var website in collection.Websites)
        {
            var diagnostics = new List<HtmlFileDiscoveryDiagnostic>();
            var files = new List<DiscoveredHtmlFile>();
            if (HasOverlappingWebsiteBoundary(website, collection.Websites))
            {
                diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                    website.SourceDirectory,
                    "HTML file discovery was skipped because this website's source boundary overlaps another website.",
                    IsError: true));
                websites.Add(new WebsiteHtmlFileInventory(website, files, diagnostics));
                continue;
            }

            var visitedFiles = new HashSet<string>(PathComparer);
            foreach (var sourceDirectory in website.SourceDirectories)
            {
                var websiteRoot = ResolveWebsiteRoot(canonicalRoot, sourceDirectory, diagnostics);
                if (websiteRoot is null)
                    continue;

                if (!Directory.Exists(websiteRoot))
                {
                    diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                        sourceDirectory,
                        "Website source directory no longer exists.",
                        IsError: true));
                    continue;
                }

                if (HasReparsePointInPath(canonicalRoot, sourceDirectory, diagnostics))
                    continue;

                DiscoverDirectoryReadOnly(
                    canonicalRoot,
                    websiteRoot,
                    sourceDirectory,
                    collection.Websites,
                    website,
                    visitedFiles,
                    files,
                    diagnostics);
            }

            websites.Add(new WebsiteHtmlFileInventory(
                website,
                files
                    .OrderBy(file => file.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(file => file.SourceRelativePath, StringComparer.Ordinal)
                    .ToArray(),
                diagnostics));
        }

        var partitioned = ApplyBoundaryPartitions(collection, canonicalRoot, websites);
        return new HtmlFileDiscoveryResult(
            canonicalRoot,
            partitioned,
            partitioned.SelectMany(website => website.Diagnostics).ToArray());
    }

    public HtmlFileDiscoveryResult Discover(
        CollectionDiscoveryResult collection,
        PathSafetyValidator pathSafety)
    {
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(pathSafety);

        if (!PathsEqual(Path.GetFullPath(collection.SourceRoot), pathSafety.SourceRoot))
        {
            throw new PathSafetyException(
                "The collection discovery root does not match the validated source root.");
        }

        var collectionDiagnostics = collection.Diagnostics
            .Where(diagnostic => diagnostic.IsError)
            .Select(diagnostic => new HtmlFileDiscoveryDiagnostic(
                diagnostic.SourceRelativePath,
                diagnostic.Message,
                IsError: true))
            .ToArray();
        if (collectionDiagnostics.Length > 0)
        {
            return new HtmlFileDiscoveryResult(
                pathSafety.SourceRoot,
                Array.Empty<WebsiteHtmlFileInventory>(),
                collectionDiagnostics);
        }

        var websites = new List<WebsiteHtmlFileInventory>();
        foreach (var website in collection.Websites)
        {
            var diagnostics = new List<HtmlFileDiscoveryDiagnostic>();
            var files = new List<DiscoveredHtmlFile>();
            if (HasOverlappingWebsiteBoundary(website, collection.Websites))
            {
                diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                    website.SourceDirectory,
                    "HTML file discovery was skipped because this website's source boundary overlaps another website.",
                    IsError: true));
                websites.Add(new WebsiteHtmlFileInventory(website, files, diagnostics));
                continue;
            }

            var visitedFiles = new HashSet<string>(PathComparer);
            foreach (var sourceDirectory in website.SourceDirectories)
            {
                var websiteRoot = ResolveWebsiteRoot(
                    pathSafety.SourceRoot,
                    sourceDirectory,
                    diagnostics);
                if (websiteRoot is null)
                {
                    continue;
                }

                if (!Directory.Exists(websiteRoot))
                {
                    diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                        sourceDirectory,
                        "Website source directory no longer exists.",
                        IsError: true));
                    continue;
                }

                if (HasReparsePointInPath(pathSafety.SourceRoot, sourceDirectory, diagnostics))
                {
                    continue;
                }

                DiscoverDirectory(
                    pathSafety.SourceRoot,
                    websiteRoot,
                    pathSafety,
                    sourceDirectory,
                    collection.Websites,
                    website,
                    visitedFiles,
                    files,
                    diagnostics);
            }

            websites.Add(new WebsiteHtmlFileInventory(
                website,
                files
                    .OrderBy(file => file.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(file => file.SourceRelativePath, StringComparer.Ordinal)
                    .ToArray(),
                diagnostics));
        }

        var partitioned = ApplyBoundaryPartitions(collection, pathSafety.SourceRoot, websites);
        return new HtmlFileDiscoveryResult(
            pathSafety.SourceRoot,
            partitioned,
            partitioned.SelectMany(website => website.Diagnostics).ToArray());
    }

    private static bool TryResolveReadOnlyRoot(string sourceRoot, out string canonicalRoot)
    {
        canonicalRoot = string.Empty;
        try
        {
            var fullPath = Path.GetFullPath(sourceRoot);
            if (!Directory.Exists(fullPath))
                return false;

            var rootInfo = new DirectoryInfo(fullPath);
            if ((rootInfo.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                var target = rootInfo.ResolveLinkTarget(returnFinalTarget: true);
                if (target is not DirectoryInfo)
                    return false;
                fullPath = target.FullName;
            }

            canonicalRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(fullPath));
            return true;
        }
        catch (Exception exception) when (
            exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    private static void DiscoverDirectoryReadOnly(
        string collectionRoot,
        string websiteRoot,
        string relativeWebsiteRoot,
        IReadOnlyList<DiscoveredWebsite> allWebsites,
        DiscoveredWebsite website,
        ISet<string> visitedFiles,
        ICollection<DiscoveredHtmlFile> files,
        ICollection<HtmlFileDiscoveryDiagnostic> diagnostics)
    {
        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(websiteRoot);

        while (pendingDirectories.TryPop(out var directory))
        {
            foreach (var filePath in EnumerateFiles(directory, collectionRoot, diagnostics))
            {
                if (!IsHtmlFile(filePath))
                    continue;

                var relativePath = ToRelativePath(collectionRoot, filePath);
                if (!IsSameOrWithin(filePath, websiteRoot))
                {
                    diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                        relativePath,
                        "HTML file is outside its discovered website root and was skipped.",
                        IsError: true));
                    continue;
                }

                if (IsReparsePoint(filePath, diagnostics))
                    continue;

                if (!visitedFiles.Add(filePath))
                    continue;

                var failureReason = TryOpenForReading(filePath);
                files.Add(new DiscoveredHtmlFile(
                    relativePath,
                    filePath,
                    IsReadable: failureReason is null,
                    failureReason));
                if (failureReason is not null)
                {
                    diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                        relativePath,
                        $"HTML file is unreadable: {failureReason}",
                        IsError: false));
                }
            }

            foreach (var childDirectory in EnumerateDirectories(directory, collectionRoot, diagnostics))
            {
                if (IsOtherWebsiteRoot(
                        ToRelativePath(collectionRoot, childDirectory),
                        relativeWebsiteRoot,
                        website,
                        allWebsites))
                    continue;
                if (IsReparsePoint(childDirectory, diagnostics))
                    continue;
                if (IsSameOrWithin(childDirectory, websiteRoot))
                    pendingDirectories.Push(childDirectory);
            }
        }
    }

    private static void DiscoverDirectory(
        string collectionRoot,
        string websiteRoot,
        PathSafetyValidator pathSafety,
        string relativeWebsiteRoot,
        IReadOnlyList<DiscoveredWebsite> allWebsites,
        DiscoveredWebsite website,
        ISet<string> visitedFiles,
        ICollection<DiscoveredHtmlFile> files,
        ICollection<HtmlFileDiscoveryDiagnostic> diagnostics)
    {
        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(websiteRoot);

        while (pendingDirectories.TryPop(out var directory))
        {
            foreach (var filePath in EnumerateFiles(directory, collectionRoot, diagnostics))
            {
                if (!IsHtmlFile(filePath))
                {
                    continue;
                }

                var relativePath = ToRelativePath(collectionRoot, filePath);
                if (!IsSameOrWithin(filePath, websiteRoot))
                {
                    diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                        relativePath,
                        "HTML file is outside its discovered website root and was skipped.",
                        IsError: true));
                    continue;
                }

                if (IsReparsePoint(filePath, diagnostics))
                {
                    continue;
                }

                if (IsSameOrWithin(filePath, pathSafety.OutputRoot) ||
                    IsSameOrWithin(pathSafety.OutputRoot, filePath))
                {
                    diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                        relativePath,
                        "Output-root content was excluded from source discovery.",
                        IsError: true));
                    continue;
                }

                if (!visitedFiles.Add(filePath))
                {
                    continue;
                }

                var failureReason = TryOpenForReading(filePath);
                files.Add(new DiscoveredHtmlFile(
                    relativePath,
                    filePath,
                    IsReadable: failureReason is null,
                    failureReason));
                if (failureReason is not null)
                {
                    diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                        relativePath,
                        $"Could not read HTML file: {failureReason}",
                        IsError: true));
                }
            }

            var childDirectories = EnumerateDirectories(directory, collectionRoot, diagnostics);
            for (var index = childDirectories.Length - 1; index >= 0; index--)
            {
                var childDirectory = childDirectories[index];
                var childRelativePath = ToRelativePath(collectionRoot, childDirectory);
                if (IsOtherWebsiteRoot(childRelativePath, relativeWebsiteRoot, website, allWebsites))
                {
                    continue;
                }

                if (IsReparsePoint(childDirectory, diagnostics))
                {
                    continue;
                }

                if (!IsSameOrWithin(childDirectory, websiteRoot))
                {
                    diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                        childRelativePath,
                        "Subdirectory resolves outside its discovered website root and was skipped.",
                        IsError: true));
                    continue;
                }

                pendingDirectories.Push(childDirectory);
            }
        }
    }

    private static string? ResolveWebsiteRoot(
        string collectionRoot,
        string sourceDirectory,
        ICollection<HtmlFileDiscoveryDiagnostic> diagnostics)
    {
        try
        {
            var normalizedRelativePath = sourceDirectory.Replace('\\', Path.DirectorySeparatorChar)
                .Replace('/', Path.DirectorySeparatorChar);
            var websiteRoot = Path.GetFullPath(Path.Combine(collectionRoot, normalizedRelativePath));
            if (!IsSameOrWithin(websiteRoot, collectionRoot))
            {
                diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                    sourceDirectory,
                    "Website source directory resolves outside the validated collection root.",
                    IsError: true));
                return null;
            }

            return websiteRoot;
        }
        catch (Exception exception) when (
            exception is ArgumentException or IOException or NotSupportedException)
        {
            diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                sourceDirectory,
                $"Could not resolve website source directory: {exception.Message}",
                IsError: true));
            return null;
        }
    }

    private static bool HasReparsePointInPath(
        string collectionRoot,
        string sourceDirectory,
        ICollection<HtmlFileDiscoveryDiagnostic> diagnostics)
    {
        var current = collectionRoot;
        if (sourceDirectory == ".")
        {
            return false;
        }

        foreach (var segment in sourceDirectory.Replace('\\', '/')
                     .Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            if (IsReparsePoint(current, diagnostics))
            {
                return true;
            }
        }

        return false;
    }

    private static string[] EnumerateFiles(
        string directory,
        string collectionRoot,
        ICollection<HtmlFileDiscoveryDiagnostic> diagnostics)
    {
        try
        {
            return Directory.GetFiles(directory)
                .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                ToRelativePath(collectionRoot, directory),
                $"Could not enumerate files in this directory: {exception.Message}",
                IsError: true));
            return Array.Empty<string>();
        }
    }

    private static string[] EnumerateDirectories(
        string directory,
        string collectionRoot,
        ICollection<HtmlFileDiscoveryDiagnostic> diagnostics)
    {
        try
        {
            return Directory.GetDirectories(directory)
                .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                ToRelativePath(collectionRoot, directory),
                $"Could not enumerate subdirectories: {exception.Message}",
                IsError: true));
            return Array.Empty<string>();
        }
    }

    private static bool IsReparsePoint(
        string path,
        ICollection<HtmlFileDiscoveryDiagnostic> diagnostics)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0)
            {
                return false;
            }

            diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                path,
                "Filesystem reparse point was skipped to keep discovery within the validated source tree.",
                IsError: false));
            return true;
        }
        catch (FileNotFoundException)
        {
            diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                path,
                "Filesystem entry disappeared during discovery and was skipped.",
                IsError: false));
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                path,
                "Filesystem entry disappeared during discovery and was skipped.",
                IsError: false));
            return true;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                path,
                $"Could not safely inspect filesystem entry: {exception.Message}",
                IsError: true));
            return true;
        }
    }

    private static string? TryOpenForReading(string path)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            return null;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return exception.Message;
        }
    }

    private static bool IsHtmlFile(string path)
    {
        var extension = Path.GetExtension(path);
        return string.Equals(extension, ".html", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(extension, ".htm", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record BoundaryPartition(
        string? WithheldReason,
        IReadOnlyList<(string Directory, string OtherWebsite)> Exclusions);

    private static BoundaryPartition ComputePartition(
        DiscoveredWebsite website,
        IReadOnlyList<DiscoveredWebsite> allWebsites)
    {
        var exclusions = new List<(string Directory, string OtherWebsite)>();
        foreach (var other in allWebsites.Where(item => !ReferenceEquals(item, website)))
        {
            foreach (var otherRoot in other.SourceDirectories)
            {
                foreach (var ownRoot in website.SourceDirectories)
                {
                    if (PathsEqual(ownRoot, otherRoot))
                    {
                        return new BoundaryPartition(
                            $"Its source directory '{ownRoot}' is also claimed by website '{other.Name}'; ownership cannot be established.",
                            Array.Empty<(string, string)>());
                    }

                    if (IsSameOrWithinRelativePath(ownRoot, otherRoot))
                    {
                        return new BoundaryPartition(
                            $"It is nested inside the source directory '{otherRoot}' of website '{other.Name}' and its independent identity is unresolved.",
                            Array.Empty<(string, string)>());
                    }

                    if (IsSameOrWithinRelativePath(otherRoot, ownRoot))
                    {
                        exclusions.Add((NormalizeRelativePath(otherRoot), other.Name));
                    }
                }
            }
        }

        if (website.IsAmbiguous && !website.IsBoundaryAmbiguityOnly)
        {
            return new BoundaryPartition(
                "Its website identity is ambiguous for reasons other than a nested boundary.",
                Array.Empty<(string, string)>());
        }

        if (website.IsAmbiguous && exclusions.Count == 0)
        {
            return new BoundaryPartition(
                "Its source boundary is flagged ambiguous and no nested boundary could be isolated.",
                Array.Empty<(string, string)>());
        }

        var outermost = exclusions
            .Where(item => !exclusions.Any(other =>
                !PathsEqual(other.Directory, item.Directory) &&
                IsSameOrWithinRelativePath(item.Directory, other.Directory)))
            .GroupBy(item => NormalizeRelativePath(item.Directory), PathComparer)
            .Select(group => group.First())
            .OrderBy(item => item.Directory, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Directory, StringComparer.Ordinal)
            .ToArray();
        return new BoundaryPartition(null, outermost);
    }

    private static IReadOnlyList<WebsiteHtmlFileInventory> ApplyBoundaryPartitions(
        CollectionDiscoveryResult collection,
        string collectionRoot,
        IReadOnlyList<WebsiteHtmlFileInventory> inventories)
    {
        var result = new List<WebsiteHtmlFileInventory>();
        var owners = new Dictionary<string, string>(PathComparer);
        foreach (var inventory in inventories)
        {
            var website = inventory.Website;
            var partition = ComputePartition(website, collection.Websites);
            if (partition.WithheldReason is not null)
            {
                var withheldCount = website.SourceDirectories
                    .Sum(directory => CountHtmlFiles(collectionRoot, directory).Count);
                result.Add(new WebsiteHtmlFileInventory(
                    website,
                    Array.Empty<DiscoveredHtmlFile>(),
                    new[]
                    {
                        new HtmlFileDiscoveryDiagnostic(
                            website.SourceDirectory,
                            "HTML file discovery was skipped because this website's source boundary overlaps another website. " +
                            partition.WithheldReason,
                            IsError: false)
                    },
                    WebsiteProcessingDisposition.Withheld,
                    null,
                    partition.WithheldReason,
                    withheldCount));
                continue;
            }

            var diagnostics = inventory.Diagnostics.ToList();
            var files = new List<DiscoveredHtmlFile>();
            foreach (var file in inventory.HtmlFiles)
            {
                if (owners.TryGetValue(file.AbsolutePath, out var owner) &&
                    !string.Equals(owner, website.Name, StringComparison.Ordinal))
                {
                    diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                        file.SourceRelativePath,
                        $"HTML file is already owned by website '{owner}' and was not assigned to '{website.Name}'.",
                        IsError: false));
                    continue;
                }

                owners[file.AbsolutePath] = website.Name;
                files.Add(file);
            }

            var excluded = partition.Exclusions
                .Select(item =>
                {
                    var listing = CountHtmlFiles(collectionRoot, item.Directory);
                    return new ExcludedBoundary(
                        item.Directory,
                        item.Directory == "."
                            ? collectionRoot
                            : Path.GetFullPath(Path.Combine(
                                collectionRoot,
                                item.Directory.Replace('/', Path.DirectorySeparatorChar))),
                        website.Name,
                        $"Nested directory belongs to unresolved candidate '{item.OtherWebsite}'; excluded from '{website.Name}' until its ownership is established.",
                        listing.Count,
                        listing);
                })
                .ToArray();
            foreach (var boundary in excluded)
            {
                diagnostics.Add(new HtmlFileDiscoveryDiagnostic(
                    boundary.RelativeDirectory,
                    $"{boundary.Reason} ({boundary.ExcludedHtmlFileCount} HTML file(s) excluded.)",
                    IsError: false));
            }

            result.Add(new WebsiteHtmlFileInventory(
                website,
                files,
                diagnostics,
                excluded.Length > 0 ? WebsiteProcessingDisposition.Partial : WebsiteProcessingDisposition.Full,
                excluded));
        }

        return result;
    }

    /// <summary>Read-only listing of HTML files below a directory, never following reparse points.</summary>
    private static List<string> CountHtmlFiles(string collectionRoot, string relativeDirectory)
    {
        var found = new List<string>();
        var start = relativeDirectory == "."
            ? collectionRoot
            : Path.GetFullPath(Path.Combine(
                collectionRoot,
                relativeDirectory.Replace('/', Path.DirectorySeparatorChar)));
        if (!IsSameOrWithin(start, collectionRoot) || !Directory.Exists(start))
            return found;

        var pending = new Stack<string>();
        pending.Push(start);
        while (pending.TryPop(out var directory))
        {
            try
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                    continue;
                foreach (var file in Directory.GetFiles(directory))
                {
                    if (IsHtmlFile(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0)
                        found.Add(ToRelativePath(collectionRoot, file));
                }

                foreach (var child in Directory.GetDirectories(directory))
                    pending.Push(child);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or NotSupportedException)
            {
            }
        }

        found.Sort(StringComparer.OrdinalIgnoreCase);
        return found;
    }

    private static bool HasOverlappingWebsiteBoundary(
        DiscoveredWebsite website,
        IReadOnlyList<DiscoveredWebsite> allWebsites) =>
        ComputePartition(website, allWebsites).WithheldReason is not null;

    private static bool IsOtherWebsiteRoot(
        string candidatePath,
        string currentWebsiteRoot,
        DiscoveredWebsite currentWebsite,
        IReadOnlyList<DiscoveredWebsite> allWebsites)
    {
        return allWebsites
            .Where(other => !ReferenceEquals(other, currentWebsite))
            .SelectMany(other => other.SourceDirectories)
            .Any(otherRoot => PathsEqual(candidatePath, otherRoot) &&
                              !IsSameOrWithinRelativePath(currentWebsiteRoot, otherRoot));
    }

    private static bool IsSameOrWithinRelativePath(string candidate, string parent)
    {
        var normalizedCandidate = NormalizeRelativePath(candidate);
        var normalizedParent = NormalizeRelativePath(parent);
        return PathsEqual(normalizedCandidate, normalizedParent) ||
               normalizedCandidate.StartsWith(
                   normalizedParent == "." ? string.Empty : normalizedParent + "/",
                   PathComparison);
    }

    private static string NormalizeRelativePath(string path) =>
        string.IsNullOrEmpty(path) || path == "."
            ? "."
            : path.Replace('\\', '/').Trim('/');

    private static bool PathsEqual(string left, string right) =>
        string.Equals(
            NormalizeRelativePath(left),
            NormalizeRelativePath(right),
            PathComparison);

    private static bool IsSameOrWithin(string candidate, string parent)
    {
        var fullCandidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));
        var fullParent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
        var parentPrefix = fullParent.EndsWith(Path.DirectorySeparatorChar)
            ? fullParent
            : fullParent + Path.DirectorySeparatorChar;
        return PathsEqual(fullCandidate, fullParent) ||
               fullCandidate.StartsWith(parentPrefix, PathComparison);
    }

    private static string ToRelativePath(string root, string path) =>
        NormalizeRelativePath(Path.GetRelativePath(root, path));
}
