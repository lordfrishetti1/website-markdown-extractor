using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class WebsiteDiscoveryService
{
    private static readonly Regex HostnameDirectoryPattern = new(
        @"^(?:www\.)?[a-z0-9](?:[a-z0-9-]*[a-z0-9])?(?:\.[a-z0-9-]+)+$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Dictionary<WebsiteEvidenceType, double> EvidenceWeights = new()
    {
        [WebsiteEvidenceType.ExplicitSourceDirectory] = 1.0,
        [WebsiteEvidenceType.ExplicitHostname] = 1.0,
        [WebsiteEvidenceType.HostnameDirectory] = 0.82,
        [WebsiteEvidenceType.CanonicalUrl] = 0.90,
        [WebsiteEvidenceType.OpenGraphUrl] = 0.82,
        [WebsiteEvidenceType.BaseUrl] = 0.68,
        [WebsiteEvidenceType.InternalLink] = 0.66,
        [WebsiteEvidenceType.RecurringDomain] = 0.52,
        [WebsiteEvidenceType.RootIndex] = 0.64,
        [WebsiteEvidenceType.TopLevelDirectory] = 0.42
    };

    public CollectionDiscoveryResult Discover(
        string sourceRoot,
        ExtractorConfiguration? configuration = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRoot);

        var diagnostics = new List<WebsiteDiscoveryDiagnostic>();
        if (!TryResolveSourceRoot(sourceRoot, diagnostics, out var canonicalRoot))
        {
            return new CollectionDiscoveryResult(sourceRoot, Array.Empty<DiscoveredWebsite>(), diagnostics);
        }

        configuration ??= new ExtractorConfiguration { ConfigVersion = YamlConfigurationLoader.SupportedConfigVersion };
        var validation = new ConfigurationValidator().Validate(configuration, "<discovery-config>");
        if (!validation.IsValid)
        {
            diagnostics.AddRange(validation.Errors.Select(error =>
                new WebsiteDiscoveryDiagnostic(null, error.ToString(), IsError: true)));
            return new CollectionDiscoveryResult(canonicalRoot, Array.Empty<DiscoveredWebsite>(), diagnostics);
        }

        var inventory = ScanCollection(canonicalRoot, diagnostics);
        var automaticCandidates = DiscoverAutomaticCandidates(inventory);
        var candidates = ApplyExplicitConfiguration(
            canonicalRoot,
            configuration,
            automaticCandidates,
            diagnostics);
        var trace = new DiscoveryTrace();
        MergeRelatedHostCandidates(candidates, trace);
        AbsorbNestedCandidates(candidates, trace);
        ResolveOverlappingBoundaries(candidates, trace);
        ResolveOutputMappings(candidates, canonicalRoot, diagnostics);
        foreach (var candidate in candidates
                     .OrderBy(candidate => candidate.PrimarySourceDirectory, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(candidate => candidate.PrimarySourceDirectory, StringComparer.Ordinal))
        {
            var evidence = candidate.Evidence
                .OrderBy(item => item.Type)
                .ThenBy(item => item.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Detail, StringComparer.Ordinal)
                .Select(item => $"{item.Type}:{item.Detail}")
                .ToArray();
            diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                candidate.PrimarySourceDirectory,
                $"Discovered website root '{candidate.PrimarySourceDirectory}' " +
                $"with hostnames [{string.Join(", ", candidate.Hostnames.Order(StringComparer.OrdinalIgnoreCase))}] " +
                $"and evidence [{string.Join("; ", evidence)}].",
                IsError: false));
        }
        if (candidates.Count == 0)
        {
            diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                null,
                "No probable website boundaries were found in the source collection.",
                IsError: false));
        }

        var orderedCandidates = candidates
            .OrderBy(candidate => candidate.SourceDirectories[0], StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate.SourceDirectories[0], StringComparer.Ordinal)
            .ThenBy(candidate => candidate.PrimaryHostname ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var websites = orderedCandidates
            .Select(candidate => candidate.ToDiscoveredWebsite(configuration.Defaults))
            .ToArray();
        for (var index = 0; index < websites.Length; index++)
        {
            trace.Candidates.Add(orderedCandidates[index].ToTraceEntry(websites[index]));
        }

        return new CollectionDiscoveryResult(canonicalRoot, websites, diagnostics, trace);
    }

    private static bool TryResolveSourceRoot(
        string sourceRoot,
        ICollection<WebsiteDiscoveryDiagnostic> diagnostics,
        out string canonicalRoot)
    {
        canonicalRoot = string.Empty;
        try
        {
            var fullPath = Path.GetFullPath(sourceRoot);
            if (!Directory.Exists(fullPath))
            {
                diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                    sourceRoot,
                    "Source root must exist and be a directory.",
                    IsError: true));
                return false;
            }

            var rootInfo = new DirectoryInfo(fullPath);
            if ((rootInfo.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                var target = rootInfo.ResolveLinkTarget(returnFinalTarget: true);
                if (target is not DirectoryInfo)
                {
                    diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                        sourceRoot,
                        "Could not safely resolve the source root directory link.",
                        IsError: true));
                    return false;
                }

                fullPath = Path.GetFullPath(target.FullName);
            }

            canonicalRoot = Path.TrimEndingDirectorySeparator(fullPath);
            return true;
        }
        catch (Exception exception) when (
            exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                sourceRoot,
                $"Could not safely resolve source root: {exception.Message}",
                IsError: true));
            return false;
        }
    }

    private static CollectionInventory ScanCollection(
        string sourceRoot,
        ICollection<WebsiteDiscoveryDiagnostic> diagnostics)
    {
        var rootNode = new DirectoryNode(".", sourceRoot);
        var nodes = new Dictionary<string, DirectoryNode>(PathComparer)
        {
            [rootNode.RelativePath] = rootNode
        };
        var pages = new List<PageSignals>();
        var pending = new Stack<DirectoryNode>();
        pending.Push(rootNode);

        while (pending.TryPop(out var node))
        {
            foreach (var file in GetFiles(node, diagnostics))
            {
                if (!IsHtmlFile(file))
                {
                    continue;
                }

                if (IsReparsePoint(file, diagnostics))
                {
                    continue;
                }

                var page = ReadPageSignals(sourceRoot, file, diagnostics);
                if (page is not null)
                {
                    node.DirectPages.Add(page);
                    pages.Add(page);
                }
            }

            var childDirectories = GetDirectories(node, diagnostics);
            for (var index = childDirectories.Length - 1; index >= 0; index--)
            {
                var childPath = childDirectories[index];
                if (IsReparsePoint(childPath, diagnostics))
                {
                    continue;
                }

                var relativePath = ToRelativePath(sourceRoot, childPath);
                var child = new DirectoryNode(relativePath, childPath);
                node.Children.Add(child);
                nodes.Add(relativePath, child);
                pending.Push(child);
            }

            node.Children.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.RelativePath, right.RelativePath));
        }

        PopulateDescendantPageCounts(rootNode);
        return new CollectionInventory(sourceRoot, rootNode, nodes, pages);
    }

    private static string[] GetFiles(DirectoryNode node, ICollection<WebsiteDiscoveryDiagnostic> diagnostics)
    {
        try
        {
            return Directory.GetFiles(node.AbsolutePath)
                .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                node.RelativePath,
                $"Could not enumerate files in this directory: {exception.Message}",
                IsError: false));
            return Array.Empty<string>();
        }
    }

    private static string[] GetDirectories(DirectoryNode node, ICollection<WebsiteDiscoveryDiagnostic> diagnostics)
    {
        try
        {
            return Directory.GetDirectories(node.AbsolutePath)
                .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                node.RelativePath,
                $"Could not enumerate subdirectories: {exception.Message}",
                IsError: false));
            return Array.Empty<string>();
        }
    }

    private static bool IsReparsePoint(string path, ICollection<WebsiteDiscoveryDiagnostic> diagnostics)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (FileNotFoundException)
        {
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                path,
                $"Could not safely inspect filesystem entry: {exception.Message}",
                IsError: false));
            return true;
        }
    }

    private static bool IsHtmlFile(string path)
    {
        var extension = Path.GetExtension(path);
        return string.Equals(extension, ".html", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(extension, ".htm", StringComparison.OrdinalIgnoreCase);
    }

    private static PageSignals? ReadPageSignals(
        string sourceRoot,
        string file,
        ICollection<WebsiteDiscoveryDiagnostic> diagnostics)
    {
        try
        {
            var markup = File.ReadAllText(file);
            var document = new HtmlParser().ParseDocument(markup);
            var relativePath = ToRelativePath(sourceRoot, file);
            var page = new PageSignals(relativePath, ToRelativePath(sourceRoot, Path.GetDirectoryName(file)!));

            foreach (var link in document.QuerySelectorAll("link[rel][href]"))
            {
                if (link.GetAttribute("rel")?
                        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                        .Contains("canonical", StringComparer.OrdinalIgnoreCase) == true)
                {
                    AddUrlEvidence(page, link.GetAttribute("href"), WebsiteEvidenceType.CanonicalUrl, relativePath);
                }
            }

            foreach (var meta in document.QuerySelectorAll("meta[property][content], meta[name][content]"))
            {
                var key = meta.GetAttribute("property") ?? meta.GetAttribute("name");
                if (string.Equals(key, "og:url", StringComparison.OrdinalIgnoreCase))
                {
                    AddUrlEvidence(page, meta.GetAttribute("content"), WebsiteEvidenceType.OpenGraphUrl, relativePath);
                }
                else if (string.Equals(key, "canonical", StringComparison.OrdinalIgnoreCase))
                {
                    AddUrlEvidence(page, meta.GetAttribute("content"), WebsiteEvidenceType.CanonicalUrl, relativePath);
                }
            }

            foreach (var baseElement in document.QuerySelectorAll("base[href]"))
            {
                AddUrlEvidence(page, baseElement.GetAttribute("href"), WebsiteEvidenceType.BaseUrl, relativePath);
            }

            foreach (var anchor in document.QuerySelectorAll("a[href]"))
            {
                if (TryGetHostname(anchor.GetAttribute("href"), out var hostname))
                {
                    page.LinkHosts.Add(new HostSignal(
                        hostname,
                        new WebsiteDiscoveryEvidence(
                            WebsiteEvidenceType.InternalLink,
                            $"Absolute link references host '{hostname}'.",
                            relativePath)));
                }
            }

            var canonicalHosts = page.UrlEvidence
                .Where(evidence => evidence.Type is WebsiteEvidenceType.CanonicalUrl or WebsiteEvidenceType.OpenGraphUrl or WebsiteEvidenceType.BaseUrl)
                .Select(evidence => GetHostnameFromEvidence(evidence.Detail))
                .Where(hostname => hostname is not null)
                .Select(hostname => hostname!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var linkSignal in page.LinkHosts.Where(signal =>
                         canonicalHosts.Any(hostname => AreHostnameAliases(hostname, signal.Hostname))))
            {
                page.Evidence.Add(linkSignal.Evidence);
                page.StrongHosts.Add(linkSignal.Hostname);
            }

            return page;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                ToRelativePath(sourceRoot, file),
                $"Could not read page discovery signals: {exception.Message}",
                IsError: false));
            return null;
        }
    }

    private static void AddUrlEvidence(
        PageSignals page,
        string? value,
        WebsiteEvidenceType type,
        string sourcePath)
    {
        if (!TryGetHostname(value, out var hostname) || value is null)
        {
            return;
        }

        var evidence = new WebsiteDiscoveryEvidence(type, value, sourcePath);
        page.UrlEvidence.Add(evidence);
        page.Evidence.Add(evidence);
        page.StrongHosts.Add(hostname);
    }

    private static bool TryGetHostname(string? value, out string hostname)
    {
        hostname = string.Empty;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        hostname = uri.IdnHost.TrimEnd('.').ToLowerInvariant();
        return hostname.Length > 0;
    }

    private static string? GetHostnameFromEvidence(string url)
    {
        return TryGetHostname(url, out var hostname) ? hostname : null;
    }

    private static int PopulateDescendantPageCounts(DirectoryNode node)
    {
        node.DescendantPageCount = node.DirectPages.Count;
        foreach (var child in node.Children)
        {
            node.DescendantPageCount += PopulateDescendantPageCounts(child);
        }

        return node.DescendantPageCount;
    }

    private static List<WebsiteCandidate> DiscoverAutomaticCandidates(CollectionInventory inventory)
    {
        var candidates = new List<WebsiteCandidate>();

        foreach (var node in inventory.Nodes.Values.OrderBy(node => node.RelativePath, StringComparer.OrdinalIgnoreCase))
        {
            if (node.RelativePath == ".")
            {
                continue;
            }

            var directoryName = Path.GetFileName(node.AbsolutePath);
            var hasNestedHostnameDirectory = inventory.Nodes.Values.Any(other =>
                !PathsEqual(other.RelativePath, node.RelativePath) &&
                IsRelativeWithin(other.RelativePath, node.RelativePath) &&
                HostnameDirectoryPattern.IsMatch(Path.GetFileName(other.AbsolutePath)));
            if (node.DescendantPageCount > 0 &&
                (node.DirectPages.Count > 0 || !hasNestedHostnameDirectory) &&
                HostnameDirectoryPattern.IsMatch(directoryName))
            {
                var hostname = NormalizeHostname(directoryName);
                var candidate = FindOrCreateCandidate(candidates, node.RelativePath, hostname);
                candidate.AddHostname(hostname);
                candidate.Evidence.Add(new WebsiteDiscoveryEvidence(
                    WebsiteEvidenceType.HostnameDirectory,
                    $"Directory name resembles hostname '{hostname}'.",
                    node.RelativePath));
            }
        }

        AddStrongUrlCandidates(inventory, candidates);
        AddRecurringLinkCandidates(inventory, candidates);
        AddDirectoryCandidates(inventory, candidates);
        MergeRootIndexCandidates(candidates);
        return candidates;
    }

    private static void AddStrongUrlCandidates(
        CollectionInventory inventory,
        ICollection<WebsiteCandidate> candidates)
    {
        var strongSignals = inventory.Pages
            .SelectMany(page => page.Evidence
                .Where(evidence => evidence.Type is WebsiteEvidenceType.CanonicalUrl or
                    WebsiteEvidenceType.OpenGraphUrl or WebsiteEvidenceType.BaseUrl)
                .Select(evidence => new HostEvidence(NormalizeHostname(GetHostnameFromEvidence(evidence.Detail)!), page, evidence)))
            .GroupBy(signal => signal.Hostname, StringComparer.OrdinalIgnoreCase);

        foreach (var group in strongSignals)
        {
            var signals = group.ToArray();
            var coveredPages = new HashSet<string>(PathComparer);
            foreach (var candidate in candidates.Where(candidate =>
                         candidate.Hostnames.Any(hostname => AreHostnameAliases(hostname, group.Key))))
            {
                foreach (var signal in signals.Where(signal => IsRelativeWithin(signal.Page.RelativeDirectory, candidate.PrimarySourceDirectory)))
                {
                    candidate.Evidence.Add(signal.Evidence);
                    candidate.AddHostname(group.Key);
                    foreach (var internalLink in signal.Page.LinkHosts.Where(link =>
                                 AreHostnameAliases(link.Hostname, group.Key)))
                    {
                        candidate.Evidence.Add(internalLink.Evidence);
                    }

                    coveredPages.Add(signal.Page.RelativePath);
                }
            }

            var uncoveredSignals = signals
                .Where(signal => !coveredPages.Contains(signal.Page.RelativePath))
                .ToArray();
            if (uncoveredSignals.Length == 0)
            {
                continue;
            }

            var commonDirectory = FindCommonDirectory(uncoveredSignals.Select(signal => signal.Page.RelativeDirectory));
            var inferred = commonDirectory == "."
                ? candidates.FirstOrDefault(candidate =>
                    candidate.Configuration is null &&
                    candidate.SourceDirectories.Count == 1 &&
                    PathsEqual(candidate.PrimarySourceDirectory, "."))
                : null;
            if (inferred is null)
            {
                inferred = FindOrCreateCandidate(candidates, commonDirectory, group.Key);
            }
            inferred.AddHostname(group.Key);
            foreach (var signal in uncoveredSignals)
            {
                inferred.Evidence.Add(signal.Evidence);
                foreach (var internalLink in signal.Page.LinkHosts.Where(link =>
                             AreHostnameAliases(link.Hostname, group.Key)))
                {
                    inferred.Evidence.Add(internalLink.Evidence);
                }
            }
        }
    }

    private static void AddRecurringLinkCandidates(
        CollectionInventory inventory,
        ICollection<WebsiteCandidate> candidates)
    {
        var recurringHosts = inventory.Pages
            .SelectMany(page => page.LinkHosts
                .Where(signal => page.StrongHosts.Count == 0)
                .Select(signal => new HostEvidence(signal.Hostname, page, signal.Evidence)))
            .GroupBy(signal => signal.Hostname, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Select(signal => signal.Page.RelativePath).Distinct(PathComparer).Count() >= 2);

        foreach (var group in recurringHosts)
        {
            var signals = group.ToArray();
            if (candidates.Any(candidate =>
                    candidate.Hostnames.Any(hostname => AreHostnameAliases(hostname, group.Key)) &&
                    signals.Any(signal => IsRelativeWithin(signal.Page.RelativeDirectory, candidate.PrimarySourceDirectory))))
            {
                foreach (var candidate in candidates.Where(candidate =>
                             candidate.Hostnames.Any(hostname => AreHostnameAliases(hostname, group.Key))))
                {
                    foreach (var signal in signals.Where(signal => IsRelativeWithin(signal.Page.RelativeDirectory, candidate.PrimarySourceDirectory)))
                    {
                        candidate.Evidence.Add(new WebsiteDiscoveryEvidence(
                            WebsiteEvidenceType.RecurringDomain,
                            $"Host '{group.Key}' recurs in absolute links.",
                            signal.Evidence.SourceRelativePath));
                    }
                }

                continue;
            }

            var commonDirectory = FindCommonDirectory(signals.Select(signal => signal.Page.RelativeDirectory));
            if (commonDirectory == ".")
            {
                continue;
            }
        }
    }

    private static void AddDirectoryCandidates(
        CollectionInventory inventory,
        ICollection<WebsiteCandidate> candidates)
    {
        foreach (var node in inventory.Nodes.Values)
        {
            if (node.DirectPages.Count == 0)
            {
                continue;
            }

            var isCollectionRoot = node.RelativePath == ".";
            var isTopLevel = !isCollectionRoot && !node.RelativePath.Contains('/');
            var indexPages = node.DirectPages.Where(page =>
                string.Equals(Path.GetFileName(page.RelativePath), "index.html", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileName(page.RelativePath), "index.htm", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (indexPages.Length > 0)
            {
                if (isCollectionRoot || isTopLevel)
                {
                    var candidate = FindOrCreateCandidate(candidates, node.RelativePath, null);
                    foreach (var page in indexPages)
                    {
                        candidate.Evidence.Add(new WebsiteDiscoveryEvidence(
                            WebsiteEvidenceType.RootIndex,
                            "Directory contains a root index page.",
                            page.RelativePath));
                    }
                }
            }
            else if (isCollectionRoot || isTopLevel)
            {
                var candidate = FindOrCreateCandidate(candidates, node.RelativePath, null);
                candidate.Evidence.Add(new WebsiteDiscoveryEvidence(
                    WebsiteEvidenceType.TopLevelDirectory,
                    isCollectionRoot
                        ? "Collection root contains HTML pages."
                        : "Top-level directory contains HTML pages.",
                    node.DirectPages[0].RelativePath));
            }
        }
    }

    private static void MergeRootIndexCandidates(ICollection<WebsiteCandidate> candidates)
    {
        foreach (var directoryCandidate in candidates
                     .Where(candidate => candidate.Hostnames.Count == 0)
                     .ToArray())
        {
            var sameRootHostCandidates = candidates
                .Where(candidate => candidate != directoryCandidate &&
                                    candidate.SourceDirectories.Count == 1 &&
                                    PathsEqual(candidate.PrimarySourceDirectory, directoryCandidate.PrimarySourceDirectory) &&
                                    candidate.Hostnames.Count > 0)
                .ToArray();
            if (sameRootHostCandidates.Length == 1)
            {
                foreach (var evidence in directoryCandidate.Evidence)
                {
                    sameRootHostCandidates[0].Evidence.Add(evidence);
                }

                candidates.Remove(directoryCandidate);
            }
            else if (sameRootHostCandidates.Length > 1)
            {
                foreach (var hostCandidate in sameRootHostCandidates)
                {
                    foreach (var evidence in directoryCandidate.Evidence)
                    {
                        hostCandidate.Evidence.Add(evidence);
                    }

                    hostCandidate.MarkAmbiguous(
                        $"Directory '{directoryCandidate.PrimarySourceDirectory}' matches several hostname identities.");
                }

                candidates.Remove(directoryCandidate);
            }
        }
    }

    private static List<WebsiteCandidate> ApplyExplicitConfiguration(
        string sourceRoot,
        ExtractorConfiguration configuration,
        IReadOnlyList<WebsiteCandidate> automaticCandidates,
        ICollection<WebsiteDiscoveryDiagnostic> diagnostics)
    {
        var candidates = automaticCandidates.ToList();
        var explicitCandidates = new List<WebsiteCandidate>();
        var hostnameOnlyDeclarations = new List<WebsiteConfiguration>();

        foreach (var website in configuration.Websites ?? new List<WebsiteConfiguration>())
        {
            var mappedDirectories = ResolveConfiguredDirectories(sourceRoot, website, diagnostics);
            if (mappedDirectories.Count == 0)
            {
                if (website.Match.Hostnames.Count > 0)
                {
                    hostnameOnlyDeclarations.Add(website);
                }

                continue;
            }

            var candidate = new WebsiteCandidate(mappedDirectories, website);
            foreach (var directory in mappedDirectories)
            {
                candidate.Evidence.Add(new WebsiteDiscoveryEvidence(
                    WebsiteEvidenceType.ExplicitSourceDirectory,
                    $"Configuration explicitly maps source directory '{directory}'.",
                    directory));
            }

            foreach (var hostname in website.Match.Hostnames)
            {
                candidate.AddHostname(NormalizeHostname(hostname));
                candidate.Evidence.Add(new WebsiteDiscoveryEvidence(
                    WebsiteEvidenceType.ExplicitHostname,
                    $"Configuration explicitly maps hostname '{hostname}'.",
                    null));
            }

            var containedAutoCandidates = candidates
                .Where(auto => mappedDirectories.Any(root => IsRelativeWithin(auto.PrimarySourceDirectory, root)))
                .ToArray();
            foreach (var auto in containedAutoCandidates)
            {
                foreach (var evidence in auto.Evidence)
                {
                    candidate.Evidence.Add(evidence);
                }

                foreach (var hostname in auto.Hostnames)
                {
                    candidate.AddHostname(hostname);
                }

                candidates.Remove(auto);
            }

            explicitCandidates.Add(candidate);
        }

        candidates.AddRange(explicitCandidates);

        foreach (var website in hostnameOnlyDeclarations)
        {
            var hosts = website.Match.Hostnames.Select(NormalizeHostname).ToArray();
            var matches = candidates.Where(candidate =>
                    candidate.Hostnames.Any(candidateHost =>
                        hosts.Any(configuredHost => AreHostnameAliases(candidateHost, configuredHost))))
                .ToArray();
            if (matches.Length == 1)
            {
                matches[0].SetConfiguration(website);
                foreach (var hostname in hosts)
                {
                    matches[0].AddHostname(hostname);
                    matches[0].Evidence.Add(new WebsiteDiscoveryEvidence(
                        WebsiteEvidenceType.ExplicitHostname,
                        $"Configuration explicitly maps hostname '{hostname}'.",
                        null));
                }
            }
            else if (matches.Length > 1)
            {
                foreach (var match in matches)
                {
                    match.MarkAmbiguous(
                        $"Configured hostname mapping for '{website.Name}' matches multiple discovered roots.");
                }

                diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                    null,
                    $"Configured website '{website.Name}' hostname mapping matches multiple discovered roots.",
                    IsError: false));
            }
            else
            {
                diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                    null,
                    $"Configured website '{website.Name}' hostname mapping did not match a discovered source root.",
                    IsError: false));
            }
        }

        return candidates;
    }

    private static List<string> ResolveConfiguredDirectories(
        string sourceRoot,
        WebsiteConfiguration website,
        ICollection<WebsiteDiscoveryDiagnostic> diagnostics)
    {
        var directories = new List<string>();
        foreach (var configuredPath in website.Match.SourceDirectories)
        {
            try
            {
                var normalizedPath = configuredPath.Replace('\\', Path.DirectorySeparatorChar);
                var fullPath = Path.GetFullPath(Path.Combine(sourceRoot, normalizedPath));
                if (!IsPathWithin(fullPath, sourceRoot))
                {
                    diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                        configuredPath,
                        $"Configured source directory for '{website.Name}' resolves outside the collection root.",
                        IsError: true));
                    continue;
                }

                if (!Directory.Exists(fullPath))
                {
                    diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                        configuredPath,
                        $"Configured source directory for '{website.Name}' does not exist in this collection.",
                        IsError: false));
                    continue;
                }

                var relative = ToRelativePath(sourceRoot, fullPath);
                if (!directories.Contains(relative, PathComparer))
                {
                    directories.Add(relative);
                }
            }
            catch (Exception exception) when (
                exception is ArgumentException or IOException or NotSupportedException)
            {
                diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                    configuredPath,
                    $"Could not resolve configured source directory for '{website.Name}': {exception.Message}",
                    IsError: false));
            }
        }

        return directories;
    }

    private static void ResolveOverlappingBoundaries(
        IReadOnlyList<WebsiteCandidate> candidates,
        DiscoveryTrace trace)
    {
        for (var leftIndex = 0; leftIndex < candidates.Count; leftIndex++)
        {
            for (var rightIndex = leftIndex + 1; rightIndex < candidates.Count; rightIndex++)
            {
                var left = candidates[leftIndex];
                var right = candidates[rightIndex];
                var overlaps = left.SourceDirectories.Any(leftRoot =>
                    right.SourceDirectories.Any(rightRoot =>
                        IsRelativeWithin(leftRoot, rightRoot) || IsRelativeWithin(rightRoot, leftRoot)));
                if (!overlaps)
                {
                    continue;
                }

                var sameRoot = left.SourceDirectories.Any(leftRoot =>
                    right.SourceDirectories.Any(rightRoot => PathsEqual(leftRoot, rightRoot)));
                var distinctHosts = left.Hostnames.Count > 0 &&
                                    right.Hostnames.Count > 0 &&
                                    !left.Hostnames.Any(leftHost =>
                                        right.Hostnames.Any(rightHost => AreHostnameAliases(leftHost, rightHost)));
                var overlapType = !sameRoot
                    ? OverlapTypes.ParentChild
                    : distinctHosts
                        ? OverlapTypes.SameRootDistinctHostnames
                        : OverlapTypes.SameRootDuplicateIdentity;
                var explanation = !sameRoot
                    ? "One website's source directory contains the other's, and neither could be established as a nested content directory or alias of the other."
                    : distinctHosts
                        ? "Multiple unrelated hostnames claim the same physical source directory."
                        : "Multiple candidate identities were assigned to the same physical source directory.";
                left.MarkAmbiguous($"{explanation} Conflicts with '{right.DisplayName}'.", boundaryOnly: !sameRoot);
                right.MarkAmbiguous($"{explanation} Conflicts with '{left.DisplayName}'.", boundaryOnly: !sameRoot);
                trace.Conflicts.Add(new BoundaryConflictEntry(
                    left.ToReference(),
                    right.ToReference(),
                    overlapType,
                    $"{explanation} {left.DescribeEvidenceBriefly()} | {right.DescribeEvidenceBriefly()}",
                    Resolved: false,
                    Resolution: null));
            }
        }
    }

    private static string NearestSubdomainRoot(string hostname) => RemoveWww(NormalizeHostname(hostname));

    private static bool AreRelatedHostnames(string left, string right)
    {
        var a = NearestSubdomainRoot(left);
        var b = NearestSubdomainRoot(right);
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase) ||
               a.EndsWith("." + b, StringComparison.OrdinalIgnoreCase) ||
               b.EndsWith("." + a, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Hostnames that are the same site (www/apex or subdomain of the same name) discovered at
    /// one physical root describe one website with several hostnames, not duplicate websites.
    /// </summary>
    private static void MergeRelatedHostCandidates(List<WebsiteCandidate> candidates, DiscoveryTrace trace)
    {
        var groups = candidates
            .Where(candidate => candidate.Configuration is null &&
                                candidate.SourceDirectories.Count == 1 &&
                                candidate.Hostnames.Count > 0)
            .GroupBy(candidate => NormalizeRelativePath(candidate.PrimarySourceDirectory), PathComparer)
            .Where(group => group.Count() > 1);
        foreach (var group in groups)
        {
            var ordered = group
                .OrderByDescending(candidate => candidate.Evidence.Count)
                .ThenBy(candidate => candidate.PrimaryHostname, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var primary = ordered[0];
            foreach (var other in ordered.Skip(1))
            {
                if (!other.Hostnames.Any(otherHost =>
                        primary.Hostnames.Any(primaryHost => AreRelatedHostnames(otherHost, primaryHost))))
                {
                    continue;
                }

                var otherReference = other.ToReference();
                var primaryReference = primary.ToReference();
                var resolution =
                    $"Merged hostnames [{string.Join(", ", other.Hostnames.Order(StringComparer.OrdinalIgnoreCase))}] " +
                    $"into website '{primary.DisplayName}' because they are related names for the same physical source root.";
                foreach (var hostname in other.Hostnames)
                {
                    primary.AddHostname(hostname);
                }

                foreach (var evidence in other.Evidence)
                {
                    primary.Evidence.Add(evidence);
                }

                candidates.Remove(other);
                trace.Candidates.Add(other.ToTraceEntry(
                    status: CandidateStatus.Rejected,
                    reason: resolution));
                trace.Conflicts.Add(new BoundaryConflictEntry(
                    primaryReference,
                    otherReference,
                    OverlapTypes.RelatedHostnames,
                    "Hostnames share a registrable name and were detected at the same source directory.",
                    Resolved: true,
                    Resolution: resolution));
            }
        }
    }

    /// <summary>
    /// A directory that only contains pages (for example a WordPress permalink folder holding
    /// index.html), or a hostname-named mirror of the enclosing website's own host, is part of the
    /// enclosing established website rather than an independent website.
    /// </summary>
    private static void AbsorbNestedCandidates(List<WebsiteCandidate> candidates, DiscoveryTrace trace)
    {
        var ordered = candidates
            .Where(candidate => candidate.Configuration is null &&
                                candidate.SourceDirectories.Count == 1 &&
                                !PathsEqual(candidate.PrimarySourceDirectory, "."))
            .OrderBy(candidate => NormalizeRelativePath(candidate.PrimarySourceDirectory).Count(ch => ch == '/'))
            .ThenBy(candidate => candidate.PrimarySourceDirectory, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var candidate in ordered)
        {
            var ancestor = candidates
                .Where(other => other != candidate &&
                                other.SourceDirectories.Any(root =>
                                    !PathsEqual(root, candidate.PrimarySourceDirectory) &&
                                    IsRelativeWithin(candidate.PrimarySourceDirectory, root)))
                .OrderByDescending(other => other.SourceDirectories
                    .Where(root => IsRelativeWithin(candidate.PrimarySourceDirectory, root))
                    .Max(root => NormalizeRelativePath(root).Length))
                .FirstOrDefault();
            if (ancestor is null)
            {
                continue;
            }

            string? overlapType = null;
            string? resolution = null;
            string? evidenceText = null;
            if (candidate.Hostnames.Count == 0 &&
                candidate.Evidence.All(item => item.Type is WebsiteEvidenceType.RootIndex or WebsiteEvidenceType.TopLevelDirectory) &&
                ancestor.IsEstablished)
            {
                overlapType = OverlapTypes.NestedContentDirectory;
                evidenceText =
                    $"Directory '{candidate.PrimarySourceDirectory}' has only page evidence " +
                    $"({string.Join(", ", candidate.Evidence.Select(item => item.Type).Distinct().Order())}) " +
                    "and no hostname, canonical URL, or explicit configuration of its own.";
                resolution =
                    $"Absorbed as a nested content directory of website '{ancestor.DisplayName}' " +
                    $"(source '{ancestor.PrimarySourceDirectory}').";
            }
            else if (candidate.Hostnames.Count > 0 &&
                     candidate.Hostnames.All(host =>
                         ancestor.Hostnames.Any(ancestorHost => AreHostnameAliases(host, ancestorHost))))
            {
                overlapType = OverlapTypes.HostnameAlias;
                evidenceText =
                    $"Directory '{candidate.PrimarySourceDirectory}' is named for hostname " +
                    $"[{string.Join(", ", candidate.Hostnames.Order(StringComparer.OrdinalIgnoreCase))}], " +
                    "which is the same host as the enclosing website.";
                resolution =
                    $"Treated as a mirror or alias of website '{ancestor.DisplayName}' " +
                    $"(source '{ancestor.PrimarySourceDirectory}'); its pages belong to that website.";
            }

            if (overlapType is null)
            {
                continue;
            }

            candidates.Remove(candidate);
            trace.Candidates.Add(candidate.ToTraceEntry(CandidateStatus.Rejected, resolution!));
            trace.Conflicts.Add(new BoundaryConflictEntry(
                ancestor.ToReference(),
                candidate.ToReference(),
                overlapType,
                evidenceText!,
                Resolved: true,
                Resolution: resolution));
        }
    }

    private static void ResolveOutputMappings(
        IReadOnlyList<WebsiteCandidate> candidates,
        string sourceRoot,
        ICollection<WebsiteDiscoveryDiagnostic> diagnostics)
    {
        foreach (var candidate in candidates)
        {
            candidate.PrepareNames();
            if (PathsEqual(candidate.PrimarySourceDirectory, "."))
            {
                var rootName = Path.GetFileName(Path.TrimEndingDirectorySeparator(sourceRoot));
                if (!string.IsNullOrWhiteSpace(rootName) &&
                    ConfigurationValidator.ValidateOutputDirectoryName(rootName) is null)
                {
                    candidate.OutputDirectoryName = rootName;
                }
            }
            if (candidate.ConfiguredOutputName is not null)
            {
                continue;
            }

            if (ConfigurationValidator.ValidateOutputDirectoryName(candidate.OutputDirectoryName) is not null)
            {
                candidate.OutputDirectoryName = CreateSafeFallbackName(candidate);
                diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                    candidate.PrimarySourceDirectory,
                    $"Unsafe inferred output directory name was replaced with '{candidate.OutputDirectoryName}'.",
                    IsError: false));
            }
        }

        var collisions = candidates
            .GroupBy(candidate => NormalizeOutputName(candidate.OutputDirectoryName), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .ToArray();
        var usedNames = candidates
            .Select(candidate => NormalizeOutputName(candidate.OutputDirectoryName))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var collision in collisions)
        {
            foreach (var candidate in collision
                         .Where(candidate => candidate.ConfiguredOutputName is null)
                         .OrderBy(candidate => candidate.PrimarySourceDirectory, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(candidate => candidate.PrimarySourceDirectory, StringComparer.Ordinal))
            {
                var originalName = candidate.OutputDirectoryName;
                var resolved = false;
                for (var hashLength = 8; hashLength <= 64; hashLength += 4)
                {
                    var proposedName = AppendStableSuffix(originalName, candidate, hashLength);
                    if (!usedNames.Add(NormalizeOutputName(proposedName)))
                    {
                        continue;
                    }

                    candidate.OutputDirectoryName = proposedName;
                    resolved = true;
                    break;
                }

                if (!resolved)
                {
                    candidate.MarkAmbiguous("Could not create a unique output directory mapping.");
                    diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                        candidate.PrimarySourceDirectory,
                        "Could not create a unique output directory mapping for this website.",
                        IsError: true));
                }
            }

            diagnostics.Add(new WebsiteDiscoveryDiagnostic(
                null,
                $"Output directory mapping collision for '{collision.Key}' was resolved with deterministic suffixes.",
                IsError: false));
        }
    }

    private static WebsiteCandidate FindOrCreateCandidate(
        ICollection<WebsiteCandidate> candidates,
        string sourceDirectory,
        string? hostname)
    {
        var existing = candidates.FirstOrDefault(candidate =>
            candidate.SourceDirectories.Count == 1 &&
            PathsEqual(candidate.PrimarySourceDirectory, sourceDirectory) &&
            (hostname is null
                ? candidate.Hostnames.Count == 0
                : candidate.Hostnames.Any(existingHost => AreHostnameAliases(existingHost, hostname))));
        if (existing is not null)
        {
            return existing;
        }

        var candidate = new WebsiteCandidate(new[] { sourceDirectory }, configuration: null);
        if (hostname is not null)
        {
            candidate.AddHostname(hostname);
        }

        candidates.Add(candidate);
        return candidate;
    }

    private static string FindCommonDirectory(IEnumerable<string> directories)
    {
        var paths = directories.Select(NormalizeRelativePath).Distinct(PathComparer).ToArray();
        if (paths.Length == 0)
        {
            return ".";
        }

        var segments = paths.Select(path => path == "." ? Array.Empty<string>() : path.Split('/')).ToArray();
        var commonLength = 0;
        while (segments.All(path => path.Length > commonLength) &&
               segments.Select(path => path[commonLength]).Distinct(PathComparer).Count() == 1)
        {
            commonLength++;
        }

        return commonLength == 0 ? "." : string.Join(Path.DirectorySeparatorChar, segments[0].Take(commonLength));
    }

    private static bool AreHostnameAliases(string left, string right)
    {
        var normalizedLeft = NormalizeHostname(left);
        var normalizedRight = NormalizeHostname(right);
        return string.Equals(normalizedLeft, normalizedRight, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(RemoveWww(normalizedLeft), RemoveWww(normalizedRight), StringComparison.OrdinalIgnoreCase);
    }

    private static string RemoveWww(string hostname) =>
        hostname.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? hostname[4..] : hostname;

    private static string NormalizeHostname(string hostname) =>
        hostname.Trim().TrimEnd('.').ToLowerInvariant();

    private static bool IsRelativeWithin(string candidate, string parent)
    {
        var normalizedCandidate = NormalizeRelativePath(candidate);
        var normalizedParent = NormalizeRelativePath(parent);
        return PathsEqual(normalizedCandidate, normalizedParent) ||
               normalizedCandidate.StartsWith(
                   normalizedParent == "." ? string.Empty : normalizedParent + "/",
                   PathComparison);
    }

    private static string NormalizeRelativePath(string path)
    {
        if (string.IsNullOrEmpty(path) || path == ".")
        {
            return ".";
        }

        return path.Replace('\\', '/').Trim('/');
    }

    private static bool PathsEqual(string left, string right) =>
        string.Equals(NormalizeRelativePath(left), NormalizeRelativePath(right), PathComparison);

    private static bool IsPathWithin(string path, string parent)
    {
        var normalizedPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var normalizedParent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
        return string.Equals(normalizedPath, normalizedParent, PathComparison) ||
               normalizedPath.StartsWith(
                   normalizedParent + Path.DirectorySeparatorChar,
                   PathComparison);
    }

    private static string ToRelativePath(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        return NormalizeRelativePath(relative);
    }

    private static string NormalizeOutputName(string name)
    {
        try
        {
            return name.Normalize(NormalizationForm.FormC).ToUpperInvariant();
        }
        catch (ArgumentException)
        {
            return name.ToUpperInvariant();
        }
    }

    private static string CreateSafeFallbackName(WebsiteCandidate candidate)
    {
        var hostname = candidate.PrimaryHostname;
        if (!string.IsNullOrWhiteSpace(hostname) &&
            ConfigurationValidator.ValidateOutputDirectoryName(hostname) is null)
        {
            return hostname;
        }

        return $"website-{GetStableHash(candidate)[..8]}";
    }

    private static string AppendStableSuffix(string name, WebsiteCandidate candidate, int hashLength)
    {
        const int maximumStemLength = 180;
        var stem = name.Length > maximumStemLength ? name[..maximumStemLength] : name;
        return $"{stem}-{GetStableHash(candidate)[..hashLength]}";
    }

    private static string GetStableHash(WebsiteCandidate candidate)
    {
        var identity = string.Join(
            "\n",
            candidate.SourceDirectories.OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .Concat(candidate.Hostnames.OrderBy(hostname => hostname, StringComparer.OrdinalIgnoreCase)));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))).ToLowerInvariant();
    }

    private static double CalculateConfidence(IReadOnlyCollection<WebsiteDiscoveryEvidence> evidence)
    {
        if (evidence.Any(item => item.Type is WebsiteEvidenceType.ExplicitSourceDirectory or WebsiteEvidenceType.ExplicitHostname))
        {
            return 1.0;
        }

        if (evidence.Count == 0)
        {
            return 0.0;
        }

        var uniqueWeights = evidence.Select(item => EvidenceWeights[item.Type]).Distinct().OrderDescending().ToArray();
        var confidence = uniqueWeights[0] + Math.Min(0.16, Math.Max(0, uniqueWeights.Length - 1) * 0.04);
        var independentFiles = evidence.Select(item => item.SourceRelativePath)
            .Where(path => path is not null)
            .Distinct(PathComparer)
            .Count();
        confidence += Math.Min(0.08, Math.Max(0, independentFiles - 1) * 0.02);
        return Math.Min(0.98, confidence);
    }

    private static StringComparer PathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private sealed class DirectoryNode(string relativePath, string absolutePath)
    {
        public string RelativePath { get; } = relativePath;
        public string AbsolutePath { get; } = absolutePath;
        public List<DirectoryNode> Children { get; } = new();
        public List<PageSignals> DirectPages { get; } = new();
        public int DescendantPageCount { get; set; }
    }

    private sealed class PageSignals(string relativePath, string relativeDirectory)
    {
        public string RelativePath { get; } = relativePath;
        public string RelativeDirectory { get; } = relativeDirectory;
        public List<WebsiteDiscoveryEvidence> Evidence { get; } = new();
        public List<WebsiteDiscoveryEvidence> UrlEvidence { get; } = new();
        public List<HostSignal> LinkHosts { get; } = new();
        public HashSet<string> StrongHosts { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed record HostSignal(string Hostname, WebsiteDiscoveryEvidence Evidence);
    private sealed record HostEvidence(string Hostname, PageSignals Page, WebsiteDiscoveryEvidence Evidence);
    private sealed record CollectionInventory(
        string SourceRoot,
        DirectoryNode Root,
        IReadOnlyDictionary<string, DirectoryNode> Nodes,
        IReadOnlyList<PageSignals> Pages);

    private sealed class WebsiteCandidate
    {
        public List<string> SourceDirectories { get; }
        public HashSet<string> Hostnames { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<WebsiteDiscoveryEvidence> Evidence { get; } = new();
        public WebsiteConfiguration? Configuration { get; private set; }
        public string? ConfiguredOutputName => Configuration?.Output?.DirectoryName;
        public string? PrimaryHostname => Hostnames.Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        public string PrimarySourceDirectory => SourceDirectories[0];
        public string OutputDirectoryName { get; set; } = string.Empty;
        public bool IsAmbiguous { get; private set; }
        public List<string> AmbiguityReasons { get; } = new();
        public string DisplayName =>
            Configuration?.Name ??
            (PrimarySourceDirectory == "." ? PrimaryHostname ?? "website" : GetDirectoryName(PrimarySourceDirectory));
        public bool IsEstablished =>
            Configuration is not null ||
            Hostnames.Count > 0 ||
            Evidence.Any(item => item.Type == WebsiteEvidenceType.RootIndex);

        public bool HasNonBoundaryAmbiguity { get; private set; }

        public void MarkAmbiguous(string reason, bool boundaryOnly = false)
        {
            IsAmbiguous = true;
            if (!boundaryOnly)
            {
                HasNonBoundaryAmbiguity = true;
            }

            if (AmbiguityReasons.Count < 20 && !AmbiguityReasons.Contains(reason))
            {
                AmbiguityReasons.Add(reason);
            }
        }

        public CandidateReference ToReference() =>
            new(DisplayName, SourceDirectories.ToArray(), Hostnames.Order(StringComparer.OrdinalIgnoreCase).ToArray());

        public string DescribeEvidenceBriefly() =>
            $"'{DisplayName}' at '{PrimarySourceDirectory}' " +
            $"(hosts [{string.Join(", ", Hostnames.Order(StringComparer.OrdinalIgnoreCase))}]; " +
            $"evidence {string.Join("/", Evidence.Select(item => item.Type).Distinct().Order())})";

        public CandidateTraceEntry ToTraceEntry(string status, string reason)
        {
            var summary = Evidence
                .GroupBy(item => item.Type)
                .OrderBy(group => group.Key)
                .Select(group => new EvidenceSummaryEntry(
                    group.Key.ToString(),
                    group.Count(),
                    group.Select(item => item.Detail)
                        .Distinct(StringComparer.Ordinal)
                        .Order(StringComparer.Ordinal)
                        .Take(3)
                        .ToArray()))
                .ToArray();
            return new CandidateTraceEntry(
                DisplayName,
                SourceDirectories.ToArray(),
                Hostnames.Order(StringComparer.OrdinalIgnoreCase).ToArray(),
                Evidence.Select(item => item.Type).Distinct()
                    .OrderByDescending(type => EvidenceWeights[type])
                    .Select(type => type.ToString())
                    .ToArray(),
                summary,
                CalculateConfidence(Evidence),
                IsAmbiguous,
                status,
                reason);
        }

        public CandidateTraceEntry ToTraceEntry(DiscoveredWebsite website)
        {
            var reason = IsAmbiguous
                ? string.Join(" ", AmbiguityReasons)
                : $"Accepted as website '{website.Name}' at source '{PrimarySourceDirectory}' " +
                  $"based on {string.Join(", ", Evidence.Select(item => item.Type).Distinct().OrderByDescending(type => EvidenceWeights[type]).Take(3))}.";
            var entry = ToTraceEntry(
                IsAmbiguous ? CandidateStatus.Unresolved : CandidateStatus.Accepted,
                reason);
            return entry with { Name = website.Name, Confidence = website.Confidence };
        }

        public WebsiteCandidate(IEnumerable<string> sourceDirectories, WebsiteConfiguration? configuration)
        {
            SourceDirectories = sourceDirectories
                .Select(NormalizeRelativePath)
                .Distinct(PathComparer)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => path, StringComparer.Ordinal)
                .ToList();
            Configuration = configuration;
        }

        public void AddHostname(string hostname) => Hostnames.Add(NormalizeHostname(hostname));

        public void SetConfiguration(WebsiteConfiguration configuration) => Configuration = configuration;

        public void PrepareNames()
        {
            if (Configuration is not null)
            {
                OutputDirectoryName = ConfiguredOutputName ?? GetDirectoryName(PrimarySourceDirectory);
                return;
            }

            var sourceName = GetDirectoryName(PrimarySourceDirectory);
            OutputDirectoryName = sourceName == "website" && PrimaryHostname is not null
                ? PrimaryHostname
                : sourceName;
        }

        public DiscoveredWebsite ToDiscoveredWebsite(ExtractorDefaults defaults)
        {
            var name = Configuration?.Name ??
                       (PrimarySourceDirectory == "." ? PrimaryHostname ?? OutputDirectoryName! : GetDirectoryName(PrimarySourceDirectory));
            var confidence = CalculateConfidence(Evidence);
            var independentSignalTypes = Evidence.Select(item => item.Type).Distinct().Count();
            var establishedCollectionRoot = PrimarySourceDirectory == "." &&
                                            !IsAmbiguous &&
                                            Evidence.Any(item => item.Type == WebsiteEvidenceType.RootIndex);
            return new DiscoveredWebsite(
                name,
                Hostnames.Order(StringComparer.OrdinalIgnoreCase).ToArray(),
                SourceDirectories.ToArray(),
                OutputDirectoryName!,
                Configuration?.Output?.Mode ?? defaults.OutputMode,
                confidence,
                Configuration is null &&
                !establishedCollectionRoot &&
                (confidence < 0.75 || IsAmbiguous || independentSignalTypes < 2),
                IsAmbiguous,
                Configuration?.Name,
                Evidence.OrderBy(item => item.Type)
                    .ThenBy(item => item.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(item => item.Detail, StringComparer.Ordinal)
                    .ToArray(),
                IsAmbiguous && !HasNonBoundaryAmbiguity);
        }

        private static string GetDirectoryName(string relativePath)
        {
            if (relativePath == ".")
            {
                return "website";
            }

            return Path.GetFileName(relativePath.TrimEnd('/', '\\'));
        }
    }
}
