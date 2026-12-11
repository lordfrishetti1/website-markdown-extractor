namespace WebsiteMarkdownExtractor.Safety;

public sealed class PathSafetyValidator
{
    private const int MaximumLinkDepth = 32;
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public string SourceRoot { get; }
    public string OutputRoot { get; }

    public PathSafetyValidator(string sourceRoot, string outputRoot)
    {
        SourceRoot = Canonicalize(sourceRoot);
        if (!Directory.Exists(SourceRoot))
        {
            throw new PathSafetyException($"Source root must exist and be a directory: {sourceRoot}");
        }

        OutputRoot = Canonicalize(outputRoot);
        if (File.Exists(OutputRoot))
        {
            throw new PathSafetyException($"Output root is a file, not a directory: {outputRoot}");
        }

        if (IsSameOrWithin(OutputRoot, SourceRoot))
        {
            throw new PathSafetyException("Output root must not be the source root or inside it.");
        }

        if (IsSameOrWithin(SourceRoot, OutputRoot))
        {
            throw new PathSafetyException("Source root must not be inside the output root.");
        }
    }

    /// <summary>
    /// Returns a canonical destination only when it is below the output root and outside the source root.
    /// Call immediately before each write.
    /// </summary>
    public string ValidateWriteDestination(string destinationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        RejectDevicePath(destinationPath);
        RejectParentTraversal(destinationPath);

        var destination = Canonicalize(destinationPath);
        if (!IsSameOrWithin(destination, OutputRoot) || PathsEqual(destination, OutputRoot))
        {
            throw new PathSafetyException($"Write destination must be below the output root: {destinationPath}");
        }

        if (IsSameOrWithin(destination, SourceRoot))
        {
            throw new PathSafetyException($"Write destination must be outside the source root: {destinationPath}");
        }

        if (Directory.Exists(destination))
        {
            throw new PathSafetyException($"Write destination is a directory: {destinationPath}");
        }

        return destination;
    }

    private static string Canonicalize(string path, int linkDepth = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        RejectDevicePath(path);

        if (linkDepth > MaximumLinkDepth)
        {
            throw new PathSafetyException($"Too many filesystem links while resolving path: {path}");
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            throw new PathSafetyException($"Could not normalize path: {path}", exception);
        }

        var volumeRoot = Path.GetPathRoot(fullPath);
        if (string.IsNullOrEmpty(volumeRoot))
        {
            throw new PathSafetyException($"Could not determine the volume root for path: {path}");
        }

        var segments = fullPath[volumeRoot.Length..]
            .Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);
        var current = volumeRoot;

        for (var index = 0; index < segments.Length; index++)
        {
            var candidate = Path.Combine(current, segments[index]);
            if (!TryGetAttributes(candidate, out var attributes))
            {
                current = candidate;
                continue;
            }

            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                var linkInfo = (attributes & FileAttributes.Directory) != 0
                    ? (FileSystemInfo)new DirectoryInfo(candidate)
                    : new FileInfo(candidate);

                FileSystemInfo? target;
                try
                {
                    target = linkInfo.ResolveLinkTarget(returnFinalTarget: true);
                }
                catch (Exception exception) when (
                    exception is IOException or UnauthorizedAccessException or NotSupportedException)
                {
                    throw new PathSafetyException($"Could not safely resolve filesystem link: {candidate}", exception);
                }

                if (target is null)
                {
                    throw new PathSafetyException($"Could not safely resolve filesystem redirection: {candidate}");
                }

                current = Canonicalize(target.FullName, linkDepth + 1);
            }
            else
            {
                current = candidate;
            }

            if (index < segments.Length - 1 && !Directory.Exists(current))
            {
                throw new PathSafetyException($"A path component is not a directory: {current}");
            }
        }

        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(current));
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            throw new PathSafetyException($"Could not canonicalize path: {path}", exception);
        }
    }

    private static bool TryGetAttributes(string path, out FileAttributes attributes)
    {
        try
        {
            attributes = File.GetAttributes(path);
            return true;
        }
        catch (FileNotFoundException)
        {
            attributes = default;
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            attributes = default;
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new PathSafetyException($"Could not inspect path component: {path}", exception);
        }
    }

    private static bool IsSameOrWithin(string candidate, string parent)
    {
        if (PathsEqual(candidate, parent))
        {
            return true;
        }

        var normalizedParent = Path.TrimEndingDirectorySeparator(parent);
        var prefix = normalizedParent.EndsWith(Path.DirectorySeparatorChar)
            ? normalizedParent
            : normalizedParent + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, PathComparison);
    }

    private static bool PathsEqual(string left, string right) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(left),
            Path.TrimEndingDirectorySeparator(right),
            PathComparison);

    private static void RejectParentTraversal(string path)
    {
        if (path.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => segment == ".."))
        {
            throw new PathSafetyException($"Write destination must not contain '..' path segments: {path}");
        }
    }

    private static void RejectDevicePath(string path)
    {
        if (OperatingSystem.IsWindows() &&
            (path.StartsWith(@"\\?\", StringComparison.Ordinal) ||
             path.StartsWith(@"\\.\", StringComparison.Ordinal)))
        {
            throw new PathSafetyException("Windows device-namespace paths are not supported for safe processing.");
        }
    }
}
