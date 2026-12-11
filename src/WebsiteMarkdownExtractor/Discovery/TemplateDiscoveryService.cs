using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class TemplateDiscoveryService
{
    private const double SimilarityThreshold = 0.58;
    private static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private static readonly Regex LongHexTokenPattern = new(
        @"(?:^|[-_])[a-f0-9]{8,}$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex GeneratedTokenPattern = new(
        @"^(?:css|jsx|sc|jss|ng|ngcontent|nghost|ember)[-_]?[a-z0-9_-]{4,}$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex NumericBuildTokenPattern = new(
        @"\d{5,}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public WebsiteTemplateDiscoveryResult Discover(
        WebsiteHtmlFileInventory website,
        IReadOnlyList<HtmlDocumentLoadResult> loadedPages)
    {
        ArgumentNullException.ThrowIfNull(website);
        ArgumentNullException.ThrowIfNull(loadedPages);

        var diagnostics = website.Diagnostics
            .Select(diagnostic => new TemplateDiscoveryDiagnostic(
                diagnostic.SourceRelativePath,
                diagnostic.Message,
                diagnostic.IsError,
                RequiresReview: diagnostic.IsError))
            .ToList();
        var inventoryPaths = website.HtmlFiles
            .Select(file => file.SourceRelativePath)
            .ToHashSet(PathComparer);
        var pagesByPath = new Dictionary<string, HtmlDocumentLoadResult>(PathComparer);

        foreach (var page in loadedPages)
        {
            if (!inventoryPaths.Contains(page.SourceRelativePath))
            {
                diagnostics.Add(new TemplateDiscoveryDiagnostic(
                    page.SourceRelativePath,
                    "Loaded page does not belong to this website's HTML inventory and was excluded.",
                    IsError: true,
                    RequiresReview: true));
                continue;
            }

            if (!pagesByPath.TryAdd(page.SourceRelativePath, page))
            {
                diagnostics.Add(new TemplateDiscoveryDiagnostic(
                    page.SourceRelativePath,
                    "Duplicate loaded page result was excluded from template discovery.",
                    IsError: true,
                    RequiresReview: true));
            }
        }

        foreach (var file in website.HtmlFiles.Where(file => !pagesByPath.ContainsKey(file.SourceRelativePath)))
        {
            diagnostics.Add(new TemplateDiscoveryDiagnostic(
                file.SourceRelativePath,
                "HTML file has no load result and was excluded from template discovery.",
                IsError: false,
                RequiresReview: true));
        }

        var eligiblePages = new List<LoadedPage>();
        foreach (var page in pagesByPath.Values
                     .OrderBy(page => page.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(page => page.SourceRelativePath, StringComparer.Ordinal))
        {
            foreach (var diagnostic in page.Diagnostics)
            {
                diagnostics.Add(new TemplateDiscoveryDiagnostic(
                    page.SourceRelativePath,
                    diagnostic.Message,
                    diagnostic.IsError,
                    diagnostic.RequiresReview));
            }

            if (page.Document is null || !page.IsSuccessful || page.RequiresReview)
            {
                if (page.Document is null && page.Diagnostics.Count == 0)
                {
                    diagnostics.Add(new TemplateDiscoveryDiagnostic(
                        page.SourceRelativePath,
                        "HTML page has no parsed document and was excluded from template discovery.",
                        IsError: true,
                        RequiresReview: true));
                }

                continue;
            }

            eligiblePages.Add(new LoadedPage(page.SourceRelativePath, page.Document));
        }

        var unstableTokens = FindUnstableTokens(eligiblePages);
        var analyzedPages = eligiblePages
            .Select(page => AnalyzePage(page, unstableTokens))
            .OrderBy(page => page.Summary.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(page => page.Summary.SourceRelativePath, StringComparer.Ordinal)
            .ToArray();

        var clusters = ClusterPages(analyzedPages);
        var templates = new List<DiscoveredTemplate>();
        var unmatchedPages = new List<string>();
        foreach (var cluster in clusters)
        {
            if (cluster.Count == 1)
            {
                unmatchedPages.Add(analyzedPages[cluster[0]].Summary.SourceRelativePath);
                continue;
            }

            templates.Add(CreateTemplate(website.Website, cluster, analyzedPages));
        }

        return new WebsiteTemplateDiscoveryResult(
            website.Website,
            analyzedPages.Select(page => page.Summary).ToArray(),
            templates.OrderBy(template => template.TemplateId, StringComparer.Ordinal).ToArray(),
            unmatchedPages
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => path, StringComparer.Ordinal)
                .ToArray(),
            diagnostics);
    }

    private static HashSet<string> FindUnstableTokens(IReadOnlyList<LoadedPage> pages)
    {
        var occurrences = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var page in pages)
        {
            foreach (var token in GetIdAndClassTokens(page.Document).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                occurrences[token] = occurrences.GetValueOrDefault(token) + 1;
            }
        }

        var minimumPageFrequency = pages.Count < 3
            ? 2
            : Math.Max(2, (int)Math.Ceiling(pages.Count * 0.20));
        return occurrences
            .Where(item => LooksUnstable(item.Key) || item.Value < minimumPageFrequency)
            .Select(item => item.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> GetIdAndClassTokens(IDocument document)
    {
        foreach (var element in document.QuerySelectorAll("[id]"))
        {
            var id = element.GetAttribute("id")?.Trim();
            if (!string.IsNullOrEmpty(id))
            {
                yield return id;
            }
        }

        foreach (var element in document.QuerySelectorAll("[class]"))
        {
            foreach (var token in GetClassTokens(element))
            {
                yield return token;
            }
        }
    }

    private static bool LooksUnstable(string token) =>
        LongHexTokenPattern.IsMatch(token) ||
        GeneratedTokenPattern.IsMatch(token) ||
        NumericBuildTokenPattern.IsMatch(token) ||
        token.Length >= 16 &&
        token.Any(char.IsLetter) &&
        token.Any(char.IsDigit);

    private static AnalyzedPage AnalyzePage(LoadedPage page, IReadOnlySet<string> unstableTokens)
    {
        var document = page.Document;
        var elements = document.QuerySelectorAll("*").ToArray();
        var stableIds = elements
            .Select(element => element.GetAttribute("id")?.Trim())
            .Where(id => !string.IsNullOrWhiteSpace(id) && !unstableTokens.Contains(id))
            .Select(id => id!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ThenBy(id => id, StringComparer.Ordinal)
            .ToArray();
        var stableClasses = elements
            .SelectMany(GetClassTokens)
            .Where(token => !unstableTokens.Contains(token))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(token => token, StringComparer.OrdinalIgnoreCase)
            .ThenBy(token => token, StringComparer.Ordinal)
            .ToArray();
        var pageUnstableTokens = GetIdAndClassTokens(document)
            .Where(unstableTokens.Contains)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(token => token, StringComparer.OrdinalIgnoreCase)
            .ThenBy(token => token, StringComparer.Ordinal)
            .ToArray();
        var roles = elements
            .SelectMany(element => (element.GetAttribute("role") ?? string.Empty)
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(role => role, StringComparer.OrdinalIgnoreCase)
            .ThenBy(role => role, StringComparer.Ordinal)
            .ToArray();
        var ancestorPaths = GetStructuralElements(document)
            .Select(element => CreateAncestorPath(element, unstableTokens))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        var chromeSignatures = GetChromeElements(document)
            .Select(element => CreateChromeSignature(element, unstableTokens))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(signature => signature, StringComparer.Ordinal)
            .ToArray();
        var body = document.QuerySelector("body");
        var visibleText = HtmlTextUtilities.GetVisibleText(body ?? document.DocumentElement);
        var linkTextLength = document.QuerySelectorAll("a")
            .Sum(anchor => HtmlTextUtilities.NormalizeWhitespace(anchor.TextContent).Length);
        var linkDensity = visibleText.Length == 0
            ? 0
            : Math.Min(1, linkTextLength / (double)visibleText.Length);
        var headingCount = document.QuerySelectorAll("h1").Length;
        var paragraphCount = document.QuerySelectorAll("p").Length;
        var hasMain = document.QuerySelector("main") is not null;
        var hasArticle = document.QuerySelector("article") is not null;
        var hasMainRole = elements.Any(element =>
            string.Equals(element.GetAttribute("role")?.Trim(), "main", StringComparison.OrdinalIgnoreCase));
        var hasOpenGraph = document.QuerySelector("meta[property^='og:']") is not null;
        var hasStructuredMetadata = document.QuerySelector("script[type='application/ld+json'], [itemscope]") is not null;
        var hasTables = document.QuerySelector("table") is not null;

        var summary = new HtmlPageStructureSummary(
            page.SourceRelativePath,
            elements.Select(element => element.TagName.ToLowerInvariant())
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray(),
            ancestorPaths,
            stableIds,
            stableClasses,
            roles,
            chromeSignatures,
            pageUnstableTokens,
            hasMain,
            hasArticle,
            hasMainRole,
            hasOpenGraph,
            hasStructuredMetadata,
            hasTables,
            headingCount,
            paragraphCount,
            visibleText.Length,
            linkDensity);

        return new AnalyzedPage(summary, BuildFeatures(summary, elements));
    }

    private static IEnumerable<IElement> GetStructuralElements(IDocument document)
    {
        var structural = document.QuerySelectorAll("main, article, [role~='main'], h1, nav, header, footer, aside")
            .ToList();
        structural.AddRange(document.QuerySelectorAll("p").Take(8));
        return structural;
    }

    private static IEnumerable<IElement> GetChromeElements(IDocument document) =>
        document.QuerySelectorAll("nav, header, footer, aside");

    private static string CreateAncestorPath(IElement element, IReadOnlySet<string> unstableTokens)
    {
        var segments = new Stack<string>();
        var current = element;
        for (var depth = 0; current is not null && depth < 6; depth++, current = current.ParentElement)
        {
            var segment = current.TagName.ToLowerInvariant();
            var id = current.GetAttribute("id")?.Trim();
            if (!string.IsNullOrEmpty(id) && !unstableTokens.Contains(id))
            {
                segment += $"#{id}";
            }

            var classes = GetClassTokens(current)
                .Where(token => !unstableTokens.Contains(token))
                .OrderBy(token => token, StringComparer.OrdinalIgnoreCase)
                .ThenBy(token => token, StringComparer.Ordinal)
                .Take(3)
                .ToArray();
            if (classes.Length > 0)
            {
                segment += $".{string.Join(".", classes)}";
            }

            var role = current.GetAttribute("role")?.Trim();
            if (!string.IsNullOrEmpty(role))
            {
                segment += $"[role={role.ToLowerInvariant()}]";
            }

            segments.Push(segment);
        }

        return string.Join(">", segments);
    }

    private static string CreateChromeSignature(IElement element, IReadOnlySet<string> unstableTokens)
    {
        var descendants = element.QuerySelectorAll("*").Prepend(element).Take(32).ToArray();
        var tagCounts = descendants
            .GroupBy(item => item.TagName.ToLowerInvariant(), StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Key}:{CountBand(group.Count())}");
        var classes = descendants
            .SelectMany(GetClassTokens)
            .Where(token => !unstableTokens.Contains(token))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(token => token, StringComparer.OrdinalIgnoreCase);
        return $"{element.TagName.ToLowerInvariant()}|{string.Join(",", tagCounts)}|{string.Join(",", classes)}";
    }

    private static Dictionary<string, double> BuildFeatures(
        HtmlPageStructureSummary summary,
        IReadOnlyList<IElement> elements)
    {
        var features = new Dictionary<string, double>(StringComparer.Ordinal);
        void Add(string feature, double weight) => features.TryAdd(feature, weight);

        foreach (var element in summary.ElementNames)
        {
            Add($"element:{element}", 0.35);
        }

        foreach (var path in summary.AncestorPaths)
        {
            Add($"path:{path}", 2.0);
        }

        foreach (var id in summary.StableIds)
        {
            Add($"id:{id.ToLowerInvariant()}", 1.4);
        }

        foreach (var token in summary.StableClassTokens)
        {
            Add($"class:{token.ToLowerInvariant()}", 1.4);
        }

        foreach (var role in summary.AriaRoles)
        {
            Add($"role:{role.ToLowerInvariant()}", 1.0);
        }

        foreach (var signature in summary.ChromeSignatures)
        {
            var category = signature.Split('|', 2)[0] switch
            {
                "nav" => "chrome-nav",
                "header" => "chrome-header",
                "footer" => "chrome-footer",
                "aside" => "chrome-sidebar",
                _ => "chrome"
            };
            Add($"{category}:{signature}", 1.8);
        }

        if (summary.HasMain)
        {
            Add("semantic:main", 1.0);
        }

        if (summary.HasArticle)
        {
            Add("semantic:article", 1.0);
        }

        if (summary.HasMainRole)
        {
            Add("semantic:role-main", 1.0);
        }

        if (summary.HasOpenGraphMetadata)
        {
            Add("metadata:open-graph", 0.4);
        }

        if (summary.HasStructuredMetadata)
        {
            Add("metadata:structured", 0.4);
        }

        if (summary.HasTables)
        {
            Add("layout:table", 0.4);
        }

        Add($"heading-count:{CountBand(summary.HeadingCount)}", 0.3);
        Add($"paragraph-count:{CountBand(summary.ParagraphCount)}", 0.35);
        Add($"text-length:{TextLengthBand(summary.VisibleTextLength)}", 0.25);
        Add($"link-density:{LinkDensityBand(summary.LinkDensity)}", 0.35);

        foreach (var table in elements.Where(element => element.TagName.Equals("TABLE", StringComparison.OrdinalIgnoreCase)))
        {
            if (table.QuerySelector("th") is not null)
            {
                Add("layout:table-with-headers", 0.3);
            }
        }

        return features;
    }

    private static List<List<int>> ClusterPages(IReadOnlyList<AnalyzedPage> pages)
    {
        var clusters = new List<List<int>>();
        for (var pageIndex = 0; pageIndex < pages.Count; pageIndex++)
        {
            var compatibleClusters = clusters
                .Select((cluster, clusterIndex) => new
                {
                    Cluster = cluster,
                    ClusterIndex = clusterIndex,
                    Scores = cluster.Select(member => CalculateSimilarity(pages[pageIndex], pages[member])).ToArray()
                })
                .Where(candidate => candidate.Scores.All(score => score >= SimilarityThreshold))
                .OrderByDescending(candidate => candidate.Scores.Average())
                .ThenBy(candidate => pages[candidate.Cluster[0]].Summary.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                .ThenBy(candidate => pages[candidate.Cluster[0]].Summary.SourceRelativePath, StringComparer.Ordinal)
                .ToArray();

            if (compatibleClusters.Length > 0)
            {
                clusters[compatibleClusters[0].ClusterIndex].Add(pageIndex);
            }
            else
            {
                clusters.Add(new List<int> { pageIndex });
            }
        }

        return clusters;
    }

    private static double CalculateSimilarity(AnalyzedPage left, AnalyzedPage right)
    {
        var allFeatures = left.Features.Keys.Union(right.Features.Keys, StringComparer.Ordinal).ToArray();
        var unionWeight = allFeatures.Sum(feature =>
            left.Features.TryGetValue(feature, out var leftWeight)
                ? leftWeight
                : right.Features[feature]);
        if (unionWeight == 0)
        {
            return 0;
        }

        var intersectionWeight = left.Features.Keys
            .Intersect(right.Features.Keys, StringComparer.Ordinal)
            .Sum(feature => Math.Min(left.Features[feature], right.Features[feature]));
        var hasStructuralAgreement = left.Features.Keys
            .Intersect(right.Features.Keys, StringComparer.Ordinal)
            .Any(feature => feature.StartsWith("path:", StringComparison.Ordinal) ||
                            feature.StartsWith("chrome-", StringComparison.Ordinal) ||
                            feature.StartsWith("semantic:", StringComparison.Ordinal) ||
                            feature.StartsWith("class:", StringComparison.Ordinal) ||
                            feature.StartsWith("id:", StringComparison.Ordinal) ||
                            feature.StartsWith("role:", StringComparison.Ordinal));
        return hasStructuralAgreement ? intersectionWeight / unionWeight : 0;
    }

    private static DiscoveredTemplate CreateTemplate(
        DiscoveredWebsite website,
        IReadOnlyList<int> cluster,
        IReadOnlyList<AnalyzedPage> pages)
    {
        var members = cluster.Select(index => pages[index]).ToArray();
        var pagePaths = members
            .Select(member => member.Summary.SourceRelativePath)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ThenBy(path => path, StringComparer.Ordinal)
            .ToArray();
        var commonFeatures = members
            .Select(member => member.Features.Keys.ToHashSet(StringComparer.Ordinal))
            .Aggregate((left, right) =>
            {
                left.IntersectWith(right);
                return left;
            });
        var allFeatures = members
            .SelectMany(member => member.Features.Keys)
            .GroupBy(feature => feature, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Key}={group.Count()}")
            .ToArray();
        var websiteIdentity = string.Join(
            "\n",
            new[] { website.Name }
                .Concat(website.SourceDirectories.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                .Concat(website.Hostnames.OrderBy(hostname => hostname, StringComparer.OrdinalIgnoreCase)));
        var identity = $"{websiteIdentity}\n{string.Join("\n", allFeatures)}";
        var templateId = $"template-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))).ToLowerInvariant()[..16]}";
        var pairScores = new List<double>();
        for (var left = 0; left < members.Length; left++)
        {
            for (var right = left + 1; right < members.Length; right++)
            {
                pairScores.Add(CalculateSimilarity(members[left], members[right]));
            }
        }

        var evidence = commonFeatures
            .OrderBy(feature => feature, StringComparer.Ordinal)
            .Select(feature => new TemplateEvidence(
                GetFeatureCategory(feature),
                feature,
                members.Length))
            .ToList();
        if (members.Any(member => member.Summary.UnstableTokens.Count > 0))
        {
            evidence.Add(new TemplateEvidence(
                "unstable-token-discount",
                "Unstable class and ID tokens were excluded from structural similarity.",
                members.Count(member => member.Summary.UnstableTokens.Count > 0)));
        }

        return new DiscoveredTemplate(
            templateId,
            pagePaths,
            pairScores.Average(),
            evidence.OrderBy(item => item.Category, StringComparer.Ordinal)
                .ThenBy(item => item.Feature, StringComparer.Ordinal)
                .ToArray());
    }

    private static string GetFeatureCategory(string feature)
    {
        var separator = feature.IndexOf(':');
        var prefix = separator < 0 ? feature : feature[..separator];
        return prefix switch
        {
            "path" => "ancestor-path",
            "class" => "stable-class-token",
            "id" => "stable-id",
            "role" => "aria-role",
            "chrome-nav" => "repeated-navigation",
            "chrome-header" => "repeated-header",
            "chrome-footer" => "repeated-footer",
            "chrome-sidebar" => "repeated-sidebar",
            "semantic" => "semantic-landmark",
            "metadata" => "metadata",
            "layout" => "layout",
            "element" => "element-name",
            _ => prefix
        };
    }

    private static IEnumerable<string> GetClassTokens(IElement element) =>
        (element.GetAttribute("class") ?? string.Empty)
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase);

    private static string CountBand(int value) => value switch
    {
        0 => "0",
        1 => "1",
        <= 4 => "2-4",
        <= 9 => "5-9",
        _ => "10+"
    };

    private static string TextLengthBand(int value) => value switch
    {
        < 250 => "short",
        < 800 => "medium",
        < 2000 => "long",
        _ => "very-long"
    };

    private static string LinkDensityBand(double value) => value switch
    {
        < 0.15 => "low",
        < 0.40 => "medium",
        _ => "high"
    };

    private sealed record LoadedPage(string SourceRelativePath, IDocument Document);

    private sealed record AnalyzedPage(
        HtmlPageStructureSummary Summary,
        IReadOnlyDictionary<string, double> Features);
}
