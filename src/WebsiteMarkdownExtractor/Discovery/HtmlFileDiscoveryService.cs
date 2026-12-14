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

        return new HtmlFileDiscoveryResult(
            canonicalRoot,
            websites,
            websites.SelectMany(website => website.Diagnostics).ToArray());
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

        return new HtmlFileDiscoveryResult(
            pathSafety.SourceRoot,
            websites,
            websites.SelectMany(website => website.Diagnostics).ToArray());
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

    private static bool HasOverlappingWebsiteBoundary(
        DiscoveredWebsite website,
        IReadOnlyList<DiscoveredWebsite> allWebsites)
    {
        if (website.IsAmbiguous)
        {
            return true;
        }

        return allWebsites
            .Where(other => !ReferenceEquals(other, website))
            .SelectMany(other => other.SourceDirectories)
            .Any(otherRoot => website.SourceDirectories.Any(websiteRoot =>
                IsSameOrWithinRelativePath(websiteRoot, otherRoot) ||
                IsSameOrWithinRelativePath(otherRoot, websiteRoot)));
    }

    private static bool IsOtherWebsiteRoot(
        string candidatePath,
        string currentWebsiteRoot,
        DiscoveredWebsite currentWebsite,
        IReadOnlyList<DiscoveredWebsite> allWebsites)
    {
        if (IsSameOrWithinRelativePath(candidatePath, currentWebsiteRoot))
        {
            return false;
        }

        return allWebsites
            .Where(other => !ReferenceEquals(other, currentWebsite))
            .SelectMany(other => other.SourceDirectories)
            .Any(otherRoot => PathsEqual(candidatePath, otherRoot));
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
