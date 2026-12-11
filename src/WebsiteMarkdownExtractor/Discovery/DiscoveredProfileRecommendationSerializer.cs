using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class DiscoveredProfileRecommendationSerializer
{
    private const int RepresentativePathLimit = 5;

    private readonly ISerializer _serializer = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .Build();

    public string Serialize(WebsiteTemplateDiscoveryResult discovery)
    {
        ArgumentNullException.ThrowIfNull(discovery);

        var website = discovery.Website;
        var recommendations = discovery.Templates
            .OrderBy(template => template.TemplateId, StringComparer.Ordinal)
            .Select(template => CreateRecommendation(discovery, template))
            .ToArray();
        var document = new DiscoveredProfileRecommendationsDocument(
            Kind: "discovered-profile-recommendations",
            RecommendationVersion: 1,
            Trust: "recommendation-only",
            Website: new RecommendationWebsiteIdentity(
                website.Name,
                SortDistinct(website.Hostnames, StringComparer.OrdinalIgnoreCase),
                SortDistinct(website.SourceDirectories, StringComparer.OrdinalIgnoreCase)),
            Recommendations: recommendations);

        return _serializer.Serialize(document);
    }

    private static DiscoveredProfileRecommendation CreateRecommendation(
        WebsiteTemplateDiscoveryResult discovery,
        DiscoveredTemplate template)
    {
        var contentSelectors = GetCandidateContentSelectors(template);
        var titleSelectors = GetCandidateTitleSelectors(template);
        var recurringExclusions = GetRecurringExclusions(template);
        var pagePaths = SortDistinct(template.PagePaths, StringComparer.OrdinalIgnoreCase);
        var warnings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "Suggestions are untrusted recommendations and are not active extraction rules."
        };

        if (recurringExclusions.Length > 0)
        {
            warnings.Add("Repeated elements are only exclusion candidates; repeated document content may be meaningful.");
        }

        if (discovery.Website.IsProvisional)
        {
            warnings.Add("Website identification is provisional and should be reviewed.");
        }

        if (discovery.Website.IsAmbiguous)
        {
            warnings.Add("Website boundaries are ambiguous and should be reviewed.");
        }

        if (!HasSemanticContentEvidence(template))
        {
            warnings.Add("Content selectors are generic candidates because no shared main/article landmark was identified.");
        }

        foreach (var diagnostic in discovery.Diagnostics.Where(item => item.RequiresReview))
        {
            var warning = string.IsNullOrWhiteSpace(diagnostic.SourceRelativePath)
                ? diagnostic.Message
                : $"{diagnostic.SourceRelativePath}: {diagnostic.Message}";
            warnings.Add(warning);
        }

        return new DiscoveredProfileRecommendation(
            template.TemplateId,
            pagePaths.Length,
            contentSelectors,
            titleSelectors,
            recurringExclusions,
            template.SimilarityConfidence,
            pagePaths.Take(RepresentativePathLimit).ToArray(),
            warnings.ToArray());
    }

    private static string[] GetCandidateContentSelectors(DiscoveredTemplate template)
    {
        var selectors = new List<string>();
        foreach (var evidence in template.Evidence)
        {
            switch (evidence.Feature)
            {
                case "semantic:main":
                    selectors.Add("main");
                    break;
                case "semantic:article":
                    selectors.Add("article");
                    break;
                case "semantic:role-main":
                    selectors.Add("[role~='main']");
                    break;
            }
        }

        if (selectors.Count == 0)
        {
            selectors.AddRange(new[] { "main", "article", "[role~='main']" });
        }

        return SortDistinct(selectors, StringComparer.Ordinal);
    }

    private static string[] GetCandidateTitleSelectors(DiscoveredTemplate template)
    {
        var selectors = new List<string> { "h1", "title" };
        if (template.Evidence.Any(evidence => evidence.Feature == "metadata:open-graph"))
        {
            selectors.Add("meta[property='og:title']");
        }

        return SortDistinct(selectors, StringComparer.Ordinal);
    }

    private static string[] GetRecurringExclusions(DiscoveredTemplate template)
    {
        var selectors = template.Evidence
            .Select(evidence => evidence.Category switch
            {
                "repeated-navigation" => "nav",
                "repeated-header" => "header",
                "repeated-footer" => "footer",
                "repeated-sidebar" => "aside",
                _ => null
            })
            .Where(selector => selector is not null)
            .Select(selector => selector!)
            .ToArray();
        return SortDistinct(selectors, StringComparer.Ordinal);
    }

    private static bool HasSemanticContentEvidence(DiscoveredTemplate template) =>
        template.Evidence.Any(evidence =>
            evidence.Feature is "semantic:main" or "semantic:article" or "semantic:role-main");

    private static string[] SortDistinct(IEnumerable<string> values, StringComparer comparer) =>
        values.Distinct(comparer)
            .OrderBy(value => value, comparer)
            .ThenBy(value => value, StringComparer.Ordinal)
            .ToArray();
}
