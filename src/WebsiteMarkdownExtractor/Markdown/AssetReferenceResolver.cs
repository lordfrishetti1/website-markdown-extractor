using System.Web;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;

namespace WebsiteMarkdownExtractor.Markdown;

public sealed class AssetReferenceResolver
{
    private static readonly Regex NavigationHrefPattern = new(
        @"^(?:index|home|back|prev(?:ious)?|next|return|up)(?:$|[._-]|\d)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex SpacerNamePattern = new(
        @"^(?:spacer\d*|blank|shim)(?:[-_].*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex TrackingNamePattern = new(
        @"(?:^|[-_.])(?:tracking|pixel|beacon)(?:[-_.]|\d|$)|^1x1(?:[-_.]|\d|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex NavigationIdentityPattern = new(
        @"(?:^|[^A-Za-z0-9])(?:nav|navigation|menu|breadcrumbs?|pagination|pager|sidebar)(?:$|[^A-Za-z0-9])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public IReadOnlyList<AssetReferenceEvidence> Resolve(
        IHtmlDocument document,
        AssetResolutionContext? context)
    {
        ArgumentNullException.ThrowIfNull(document);

        var evidence = new List<AssetReferenceEvidence>();
        foreach (var image in document.QuerySelectorAll("img").ToArray())
        {
            var original = image.GetAttribute("src")?.Trim();
            var imageContext = GetImageContext(image);
            if (string.IsNullOrWhiteSpace(original))
            {
                evidence.Add(CreateEvidence(
                    string.Empty,
                    null,
                    AssetReferenceStatus.Malformed,
                    "Image element has no src reference.",
                    imageContext));
                continue;
            }

            if (IsUnsafeReference(original))
            {
                evidence.Add(CreateEvidence(
                    original,
                    null,
                    AssetReferenceStatus.Unsafe,
                    "Image reference uses an unsafe active-content scheme.",
                    imageContext));
                continue;
            }

            if (IsDecorative(image, original, imageContext))
            {
                evidence.Add(CreateEvidence(
                    original,
                    null,
                    AssetReferenceStatus.Decorative,
                    "Image has explicit decorative or tracking evidence.",
                    imageContext));
                continue;
            }

            if (Uri.TryCreate(original, UriKind.Absolute, out var absoluteUri))
            {
                if (!absoluteUri.IsFile)
                {
                    evidence.Add(CreateEvidence(
                        original,
                        absoluteUri.AbsoluteUri,
                        AssetReferenceStatus.RemoteReference,
                        "Absolute remote image reference was preserved without downloading.",
                        imageContext));
                }
                else
                {
                    ResolveLocalReference(
                        original,
                        absoluteUri.LocalPath,
                        context,
                        imageContext,
                        evidence);
                }
                continue;
            }

            if (original.StartsWith("//", StringComparison.Ordinal))
            {
                evidence.Add(CreateEvidence(
                    original,
                    "https:" + original,
                    AssetReferenceStatus.RemoteReference,
                    "Protocol-relative image reference was preserved.",
                    imageContext));
                continue;
            }

            ResolveLocalReference(
                original,
                ResolveLocalPath(original, context),
                context,
                imageContext,
                evidence);
        }
        return evidence;
    }

    private static void ResolveLocalReference(
        string original,
        string? resolvedPath,
        AssetResolutionContext? context,
        ImageReferenceContext imageContext,
        ICollection<AssetReferenceEvidence> evidence)
    {
        if (string.IsNullOrWhiteSpace(resolvedPath) || context is null)
        {
            evidence.Add(CreateEvidence(
                original,
                resolvedPath,
                AssetReferenceStatus.Malformed,
                "Relative image reference could not be resolved safely.",
                imageContext));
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
                evidence.Add(CreateEvidence(
                    original,
                    resolvedPath,
                    AssetReferenceStatus.Malformed,
                    "Image reference escapes the source root.",
                    imageContext));
                return;
            }

            if (File.Exists(resolvedPath))
            {
                evidence.Add(CreateEvidence(
                    original,
                    relative.Replace('\\', '/'),
                    AssetReferenceStatus.LocalFound,
                    "Local image target exists beneath the source root.",
                    imageContext));
            }
            else
            {
                evidence.Add(CreateEvidence(
                    original,
                    relative.Replace('\\', '/'),
                    AssetReferenceStatus.LocalMissing,
                    "Local image target is missing from the source archive.",
                    imageContext));
            }
        }
        catch (Exception exception) when (
            exception is NotSupportedException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            evidence.Add(CreateEvidence(
                original,
                null,
                AssetReferenceStatus.Malformed,
                $"Image reference could not be normalized: {exception.Message}",
                imageContext));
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
        catch (UriFormatException)
        {
            return null;
        }
        if (decoded.StartsWith("\\\\", StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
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
        catch (Exception exception) when (
            exception is NotSupportedException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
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

    private static AssetReferenceEvidence CreateEvidence(
        string original,
        string? resolved,
        AssetReferenceStatus status,
        string description,
        ImageReferenceContext imageContext) =>
        new(original, resolved, status, description)
        {
            AltText = imageContext.AltText,
            TitleText = imageContext.TitleText,
            Caption = imageContext.Caption,
            LinkTarget = imageContext.LinkTarget,
            IsNavigationLinked = imageContext.IsNavigationLinked,
            NavigationEvidence = imageContext.NavigationEvidence
        };

    private static ImageReferenceContext GetImageContext(IElement image)
    {
        var anchor = image.Closest("a");
        var linkTarget = anchor?.GetAttribute("href")?.Trim();
        var navigationEvidence = anchor is null
            ? null
            : GetNavigationEvidence(anchor, linkTarget);
        return new ImageReferenceContext(
            image.GetAttribute("alt")?.Trim() ?? string.Empty,
            image.GetAttribute("title")?.Trim(),
            GetImageCaption(image),
            linkTarget,
            navigationEvidence is not null,
            navigationEvidence);
    }

    private static string? GetNavigationEvidence(
        IElement anchor,
        string? linkTarget)
    {
        for (var element = anchor; element is not null; element = element.ParentElement)
        {
            var role = element.GetAttribute("role")?.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();
            if (element.TagName.Equals("NAV", StringComparison.OrdinalIgnoreCase) ||
                role.Any(token => token.Equals("navigation", StringComparison.OrdinalIgnoreCase) ||
                                  token.Equals("menu", StringComparison.OrdinalIgnoreCase) ||
                                  token.Equals("menuitem", StringComparison.OrdinalIgnoreCase)) ||
                ContainsNavigationIdentity(string.Join(
                    " ",
                    element.Id,
                    element.ClassName,
                    element.GetAttribute("data-purpose"))))
            {
                return "semantic navigation element or identity";
            }
        }

        if (IsImageOnlyLink(anchor) && IsLocalReference(linkTarget))
        {
            if (IsNavigationTarget(linkTarget))
            {
                return "image-only link to a navigation-like page target";
            }

            if (IsRolloverNavigationGroup(anchor))
            {
                return "image-only local links in a table navigation group with rollover status behavior";
            }
        }

        return null;
    }

    private static bool IsRolloverNavigationGroup(IElement anchor)
    {
        if (!HasRolloverStatusBehavior(anchor) ||
            anchor.Closest("table") is not { } table)
        {
            return false;
        }

        var distinctTargets = table.QuerySelectorAll("a[href]")
            .Where(link =>
                IsImageOnlyLink(link) &&
                IsLocalReference(link.GetAttribute("href")) &&
                HasRolloverStatusBehavior(link))
            .Select(link => link.GetAttribute("href")?.Trim())
            .Where(target => !string.IsNullOrWhiteSpace(target))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .Count();
        return distinctTargets >= 3;
    }

    private static bool HasRolloverStatusBehavior(IElement anchor)
    {
        var mouseover = anchor.GetAttribute("onmouseover");
        var mouseout = anchor.GetAttribute("onmouseout");
        return !string.IsNullOrWhiteSpace(mouseover) &&
               !string.IsNullOrWhiteSpace(mouseout) &&
               mouseover.Contains("window.status", StringComparison.OrdinalIgnoreCase) &&
               mouseout.Contains("window.status", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsNavigationIdentity(string identity)
    {
        var tokenSource = Regex.Replace(
            identity,
            @"([a-z0-9])([A-Z])",
            "$1 $2",
            RegexOptions.CultureInvariant);
        if (NavigationIdentityPattern.IsMatch(tokenSource))
        {
            return true;
        }

        return identity.Contains("toplinks", StringComparison.OrdinalIgnoreCase) ||
               identity.Contains("subnav", StringComparison.OrdinalIgnoreCase) ||
               identity.Contains("sitenav", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsImageOnlyLink(IElement anchor)
    {
        if (anchor.QuerySelectorAll("img").Length != 1)
        {
            return false;
        }

        foreach (var node in anchor.ChildNodes)
        {
            if (node is IElement element &&
                element.TagName.Equals("IMG", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(node.TextContent))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLocalReference(string? reference) =>
        !string.IsNullOrWhiteSpace(reference) &&
        !reference.StartsWith("//", StringComparison.Ordinal) &&
        (!Uri.TryCreate(reference, UriKind.Absolute, out var uri) || uri.IsFile);

    private static bool IsNavigationTarget(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return false;
        }

        var path = reference.Split('#', 2)[0].Split('?', 2)[0].Replace('\\', '/');
        var fileName = path[(path.LastIndexOf('/') + 1)..];
        return NavigationHrefPattern.IsMatch(fileName);
    }

    private static string? GetImageCaption(IElement image)
    {
        var figure = image.ParentElement;
        while (figure is not null && !figure.TagName.Equals("FIGURE", StringComparison.OrdinalIgnoreCase))
        {
            figure = figure.ParentElement;
        }

        var caption = figure?.QuerySelector("figcaption")?.TextContent?.Trim();
        return string.IsNullOrWhiteSpace(caption) ? null : caption;
    }

    private static bool IsDecorative(
        IElement image,
        string original,
        ImageReferenceContext imageContext)
    {
        if (!string.IsNullOrWhiteSpace(imageContext.AltText) ||
            !string.IsNullOrWhiteSpace(imageContext.TitleText) ||
            !string.IsNullOrWhiteSpace(imageContext.Caption))
        {
            return false;
        }

        var role = image.GetAttribute("role")?.Trim();
        var width = image.GetAttribute("width");
        var height = image.GetAttribute("height");
        var path = original.Split('#', 2)[0].Split('?', 2)[0].Replace('\\', '/');
        var fileName = Path.GetFileNameWithoutExtension(path);
        var trackingName = TrackingNamePattern.IsMatch(fileName);
        var spacerName = SpacerNamePattern.IsMatch(fileName);
        var isOnePixel = TryDimension(width) == 1 && TryDimension(height) == 1;
        var explicitDecoration =
            string.Equals(role, "presentation", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(image.GetAttribute("aria-hidden"), "true", StringComparison.OrdinalIgnoreCase);
        var smallNavigationImage = imageContext.IsNavigationLinked &&
                                   (TryDimension(width) is >= 1 and <= 16 ||
                                    TryDimension(height) is >= 1 and <= 16);
        return trackingName || spacerName || isOnePixel ||
               explicitDecoration || smallNavigationImage;
    }

    private static int TryDimension(string? value)
    {
        return int.TryParse(value?.Trim().TrimEnd('p', 'x'), out var result)
            ? result
            : -1;
    }

    private sealed record ImageReferenceContext(
        string AltText,
        string? TitleText,
        string? Caption,
        string? LinkTarget,
        bool IsNavigationLinked,
        string? NavigationEvidence);
}
