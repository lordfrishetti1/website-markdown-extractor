using System.Web;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;

namespace WebsiteMarkdownExtractor.Markdown;

public sealed class AssetReferenceResolver
{
    public IReadOnlyList<AssetReferenceEvidence> Resolve(
        IHtmlDocument document,
        AssetResolutionContext? context)
    {
        ArgumentNullException.ThrowIfNull(document);

        var evidence = new List<AssetReferenceEvidence>();
        foreach (var image in document.QuerySelectorAll("img").ToArray())
        {
            var original = image.GetAttribute("src")?.Trim();
            if (string.IsNullOrWhiteSpace(original))
            {
                evidence.Add(new AssetReferenceEvidence(
                    string.Empty,
                    null,
                    AssetReferenceStatus.Malformed,
                    "Image element has no src reference."));
                continue;
            }

            if (IsUnsafeReference(original))
            {
                evidence.Add(new AssetReferenceEvidence(
                    original,
                    null,
                    AssetReferenceStatus.Unsafe,
                    "Image reference uses an unsafe active-content scheme."));
                continue;
            }

            if (IsDecorative(image, original))
            {
                evidence.Add(new AssetReferenceEvidence(
                    original,
                    null,
                    AssetReferenceStatus.Decorative,
                    "Image appears decorative or is a tracking pixel."));
                continue;
            }

            if (Uri.TryCreate(original, UriKind.Absolute, out var absoluteUri))
            {
                if (!absoluteUri.IsFile)
                {
                    evidence.Add(new AssetReferenceEvidence(
                        original,
                        absoluteUri.AbsoluteUri,
                        AssetReferenceStatus.RemoteReference,
                        "Absolute remote image reference was preserved without downloading."));
                }
                else
                {
                    ResolveLocalReference(original, absoluteUri.LocalPath, context, evidence);
                }
                continue;
            }

            if (original.StartsWith("//", StringComparison.Ordinal))
            {
                evidence.Add(new AssetReferenceEvidence(
                    original,
                    "https:" + original,
                    AssetReferenceStatus.RemoteReference,
                    "Protocol-relative image reference was preserved."));
                continue;
            }

            ResolveLocalReference(original, ResolveLocalPath(original, context), context, evidence);
        }
        return evidence;
    }

    private static void ResolveLocalReference(
        string original,
        string? resolvedPath,
        AssetResolutionContext? context,
        ICollection<AssetReferenceEvidence> evidence)
    {
        if (string.IsNullOrWhiteSpace(resolvedPath) || context is null)
        {
            evidence.Add(new AssetReferenceEvidence(
                original,
                resolvedPath,
                AssetReferenceStatus.Malformed,
                "Relative image reference could not be resolved safely."));
            return;
        }

        try
        {
            resolvedPath = Path.GetFullPath(resolvedPath);
            var sourceRoot = Path.GetFullPath(context.SourceRoot);
            var relative = Path.GetRelativePath(sourceRoot, resolvedPath);
            if (relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relative == ".." ||
                Path.IsPathRooted(relative))
            {
                evidence.Add(new AssetReferenceEvidence(
                    original,
                    resolvedPath,
                    AssetReferenceStatus.Malformed,
                    "Image reference escapes the source root."));
                return;
            }

            if (File.Exists(resolvedPath))
            {
                evidence.Add(new AssetReferenceEvidence(
                    original,
                    relative.Replace('\\', '/'),
                    AssetReferenceStatus.LocalFound,
                    "Downloaded local image target exists beneath the source root."));
            }
            else
            {
                evidence.Add(new AssetReferenceEvidence(
                    original,
                    relative.Replace('\\', '/'),
                    AssetReferenceStatus.LocalMissing,
                    "Local image target is missing from the source archive."));
            }
        }
        catch (Exception exception) when (
            exception is NotSupportedException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            evidence.Add(new AssetReferenceEvidence(
                original,
                null,
                AssetReferenceStatus.Malformed,
                $"Image reference could not be normalized: {exception.Message}"));
        }
    }

    private static string? ResolveLocalPath(
        string reference,
        AssetResolutionContext? context)
    {
        if (context is null)
        {
            return null;
        }

        var pathOnly = reference.Split('#', 2)[0].Split('?', 2)[0].Trim();
        if (string.IsNullOrWhiteSpace(pathOnly))
        {
            return null;
        }

        string decoded;
        try
        {
            decoded = Uri.UnescapeDataString(pathOnly.Replace('/', '\\'));
        }
        catch
        {
            return null;
        }
        if (decoded.StartsWith("\\\\", StringComparison.Ordinal))
        {
            return null;
        }

        if (decoded.StartsWith("\\", StringComparison.Ordinal))
        {
            return Path.GetFullPath(
                Path.Combine(context.SourceRoot, decoded.TrimStart('\\')));
        }

        var baseDirectory = Path.GetDirectoryName(context.SourceHtmlPath);
        return baseDirectory is null
            ? null
            : Path.GetFullPath(Path.Combine(baseDirectory, decoded));
    }

    private static bool IsUnsafeReference(string reference)
    {
        var normalized = new string(reference
            .Where(character => !char.IsControl(character) && !char.IsWhiteSpace(character))
            .ToArray())
            .ToLowerInvariant();
        return normalized.StartsWith("javascript:", StringComparison.Ordinal) ||
               normalized.StartsWith("vbscript:", StringComparison.Ordinal) ||
               normalized.StartsWith("data:", StringComparison.Ordinal);
    }

    private static bool IsDecorative(IElement image, string original)
    {
        var alt = image.GetAttribute("alt")?.Trim() ?? string.Empty;
        var role = image.GetAttribute("role")?.Trim();
        var width = image.GetAttribute("width");
        var height = image.GetAttribute("height");
        var trackingName = original.Contains("tracking", StringComparison.OrdinalIgnoreCase) ||
                           original.Contains("pixel", StringComparison.OrdinalIgnoreCase) ||
                           original.Contains("beacon", StringComparison.OrdinalIgnoreCase) ||
                           original.Contains("/1x1.", StringComparison.OrdinalIgnoreCase);
        var isOnePixel = TryDimension(width) == 1 && TryDimension(height) == 1;
        var explicitDecoration =
            string.Equals(role, "presentation", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(image.GetAttribute("aria-hidden"), "true", StringComparison.OrdinalIgnoreCase);
        return trackingName || isOnePixel || explicitDecoration ||
               (alt.Length == 0 && width is not null && TryDimension(width) <= 16);
    }

    private static int TryDimension(string? value)
    {
        return int.TryParse(value?.Trim().TrimEnd('p', 'x'), out var result)
            ? result
            : -1;
    }
}
