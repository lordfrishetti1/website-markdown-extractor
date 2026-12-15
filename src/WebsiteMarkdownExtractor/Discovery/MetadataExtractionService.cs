using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class MetadataExtractionService
{
    private static readonly string[] AuthorMetaNames =
    {
        "author", "citation_author", "citation-author", "dc.creator",
        "dcterms.creator", "article:author", "parsely-author"
    };

    private static readonly string[] PublicationMetaNames =
    {
        "date", "publishdate", "publish_date", "publication_date",
        "dc.date", "dcterms.date", "dcterms.created",
        "article:published_time", "citation_publication_date",
        "citation-date"
    };

    private static readonly string[] ModificationMetaNames =
    {
        "last-modified", "last_modified", "modified", "dcterms.modified",
        "article:modified_time", "dateModified"
    };

    public AuthorDateMetadataResult Extract(
        IDocument document,
        PageConfigurationResolution? configuration)
    {
        ArgumentNullException.ThrowIfNull(document);

        var evidence = new List<MetadataEvidence>();
        var author = ExtractAuthor(document, configuration, evidence);
        var publication = ExtractDate(document, PublicationMetaNames, "publication-date", evidence);
        var modification = ExtractDate(document, ModificationMetaNames, "modification-date", evidence);
        var originalDateText = ExtractOriginalDateText(document, evidence);

        if (publication is null && originalDateText is not null)
        {
            publication = originalDateText;
            evidence.Add(new MetadataEvidence(
                "date",
                "historical-date-text",
                "Publication date text came from article-level visible text and was preserved without inference.",
                MetadataConfidenceCategory.Medium));
        }

        var confidence = MetadataConfidenceCategory.Low;
        if (evidence.Any(item => item.Confidence == MetadataConfidenceCategory.High))
        {
            confidence = evidence.Any(item => item.Confidence == MetadataConfidenceCategory.Medium)
                ? MetadataConfidenceCategory.Medium
                : MetadataConfidenceCategory.High;
        }
        else if (evidence.Any(item => item.Confidence == MetadataConfidenceCategory.Medium))
        {
            confidence = MetadataConfidenceCategory.Medium;
        }

        return new AuthorDateMetadataResult
        {
            Author = author,
            PublicationDate = publication,
            ModificationDate = modification,
            OriginalDateText = originalDateText,
            Confidence = confidence,
            RequiresReview = author is null && publication is null && modification is null,
            Evidence = evidence
        };
    }

    private static string? ExtractAuthor(
        IDocument document,
        PageConfigurationResolution? configuration,
        ICollection<MetadataEvidence> evidence)
    {
        if (configuration is not null &&
            !configuration.NeedsReview)
        {
            foreach (var selector in configuration.Profile.AuthorSelectors.Value)
            {
                var element = document.QuerySelector(selector);
                var value = CleanText(element?.GetAttribute("content") ??
                                     element?.GetAttribute("datetime") ??
                                     element?.TextContent);
                if (IsPlausibleAuthor(value, element))
                {
                    evidence.Add(new MetadataEvidence(
                        "author",
                        "configured-author-selector",
                        $"Author text matched resolved selector '{selector}'.",
                        MetadataConfidenceCategory.High));
                    return value;
                }
            }
        }

        foreach (var meta in document.QuerySelectorAll(
                     "meta[name], meta[property], meta[itemprop]"))
        {
            var name = FirstAttribute(meta, "name", "property", "itemprop");
            var content = CleanText(meta.GetAttribute("content"));
            if (AuthorMetaNames.Contains(name, StringComparer.OrdinalIgnoreCase) &&
                IsPlausibleAuthor(content, meta))
            {
                evidence.Add(new MetadataEvidence(
                    "author",
                    "author-metadata",
                    $"Author text came from metadata field '{name}'.",
                    MetadataConfidenceCategory.High));
                return content;
            }
        }

        foreach (var element in document.QuerySelectorAll(
                     "[itemprop='author'], [itemprop='author'] [itemprop='name'], " +
                     ".byline, .author, [rel='author']"))
        {
            var value = CleanText(element.TextContent);
            if (IsPlausibleAuthor(value, element))
            {
                evidence.Add(new MetadataEvidence(
                    "author",
                    "author-byline",
                    "Author text came from a byline or author microdata element.",
                    MetadataConfidenceCategory.Medium));
                return value;
            }
        }

        foreach (var script in document.QuerySelectorAll("script[type='application/ld+json']"))
        {
            try
            {
                using var json = JsonDocument.Parse(script.TextContent);
                var author = FindJsonAuthor(json.RootElement);
                if (IsPlausibleAuthor(author, null))
                {
                    evidence.Add(new MetadataEvidence(
                        "author",
                        "schema-org-author",
                        "Author text came from Schema.org JSON-LD.",
                        MetadataConfidenceCategory.High));
                    return author;
                }
            }
            catch (JsonException)
            {
                // Malformed metadata is ignored rather than inferred.
            }
        }

        return null;
    }

    private static string? ExtractDate(
        IDocument document,
        IEnumerable<string> names,
        string category,
        ICollection<MetadataEvidence> evidence)
    {
        foreach (var meta in document.QuerySelectorAll(
                     "meta[name], meta[property], meta[itemprop], time[itemprop], time"))
        {
            var name = FirstAttribute(meta, "name", "property", "itemprop");
            var raw = CleanText(meta.GetAttribute("content") ??
                                meta.GetAttribute("datetime") ??
                                meta.TextContent);
            var matches = name is not null &&
                          (names.Contains(name, StringComparer.OrdinalIgnoreCase) ||
                           name.Contains(category.Contains("modification") ? "modified" : "published",
                               StringComparison.OrdinalIgnoreCase));
            if (!matches || raw is null)
            {
                continue;
            }

            evidence.Add(new MetadataEvidence(
                category,
                "structured-date",
                $"Date text came from metadata field '{name}'.",
                DateTimeOffset.TryParse(raw, out _) ||
                Regex.IsMatch(raw, @"^\d{4}[-/]\d{1,2}[-/]\d{1,2}")
                    ? MetadataConfidenceCategory.High
                    : MetadataConfidenceCategory.Medium));
            return raw;
        }

        foreach (var script in document.QuerySelectorAll("script[type='application/ld+json']"))
        {
            try
            {
                using var json = JsonDocument.Parse(script.TextContent);
                var raw = FindJsonDate(
                    json.RootElement,
                    category.Contains("modification") ? "dateModified" : "datePublished");
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    evidence.Add(new MetadataEvidence(
                        category,
                        "schema-org-date",
                        $"Date text came from Schema.org JSON-LD.",
                        DateTimeOffset.TryParse(raw, out _) ||
                        Regex.IsMatch(raw, @"^\d{4}[-/]\d{1,2}[-/]\d{1,2}")
                            ? MetadataConfidenceCategory.High
                            : MetadataConfidenceCategory.Medium));
                    return raw;
                }
            }
            catch (JsonException)
            {
            }
        }

        return null;
    }

    private static string? ExtractOriginalDateText(
        IDocument document,
        ICollection<MetadataEvidence> evidence)
    {
        foreach (var element in document.QuerySelectorAll(
                     "time[datetime], time.published, .published, .publication-date, " +
                     ".post-date, .entry-date, [itemprop='datePublished']"))
        {
            var text = CleanText(element.TextContent);
            var datetime = CleanText(element.GetAttribute("datetime"));
            if (text is null)
            {
                continue;
            }

            evidence.Add(new MetadataEvidence(
                "date",
                "visible-date-text",
                "Date text came from a publication/byline element.",
                datetime is not null ? MetadataConfidenceCategory.High : MetadataConfidenceCategory.Medium));
            return datetime is not null && DateTimeOffset.TryParse(datetime, out _)
                ? datetime
                : text;
        }

        var datePattern = new Regex(
            @"\b(?:January|February|March|April|May|June|July|August|September|October|November|December)\s+\d{1,2},?\s+\d{4}\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var bodyText = HtmlTextUtilities.GetVisibleText(
            document.Body ?? document.DocumentElement as IElement);
        var match = datePattern.Match(bodyText);
        if (match.Success)
        {
            evidence.Add(new MetadataEvidence(
                "date",
                "historical-visible-date",
                "A historical-looking date was found in visible publication text.",
                MetadataConfidenceCategory.Medium));
            return match.Value;
        }
        return null;
    }

    private static bool IsPlausibleAuthor(string? value, IElement? element)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 200)
        {
            return false;
        }
        if (value.Contains("website", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("publisher", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("copyright", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        if (element is not null)
        {
            var identity = string.Join(" ",
                element.GetAttribute("class"),
                element.GetAttribute("id"),
                element.GetAttribute("itemprop")).ToLowerInvariant();
            if (identity.Contains("owner") ||
                identity.Contains("publisher") ||
                identity.Contains("quoted") ||
                identity.Contains("citation"))
            {
                return false;
            }
        }
        return true;
    }

    private static string? FindJsonAuthor(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
            {
                var author = FindJsonAuthor(child);
                if (author is not null)
                {
                    return author;
                }
            }
        }
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("author", out var author))
            {
                if (author.ValueKind == JsonValueKind.String)
                {
                    return CleanText(author.GetString());
                }
                if (author.ValueKind == JsonValueKind.Object)
                {
                    foreach (var name in new[] { "name", "alternateName" })
                    {
                        if (author.TryGetProperty(name, out var authorName))
                        {
                            return CleanText(authorName.GetString());
                        }
                    }
                }
                if (author.ValueKind == JsonValueKind.Array)
                {
                    foreach (var child in author.EnumerateArray())
                    {
                        var result = FindJsonAuthor(child);
                        if (result is not null)
                        {
                            return result;
                        }
                    }
                }
            }
            foreach (var property in element.EnumerateObject())
            {
                var result = FindJsonAuthor(property.Value);
                if (result is not null)
                {
                    return result;
                }
            }
        }
        return null;
    }

    private static string? FindJsonDate(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty(propertyName, out var value) &&
                value.ValueKind == JsonValueKind.String)
            {
                return CleanText(value.GetString());
            }
            foreach (var property in element.EnumerateObject())
            {
                var result = FindJsonDate(property.Value, propertyName);
                if (result is not null)
                {
                    return result;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
            {
                var result = FindJsonDate(child, propertyName);
                if (result is not null)
                {
                    return result;
                }
            }
        }
        return null;
    }

    private static string? FirstAttribute(IElement element, params string[] names)
    {
        foreach (var name in names)
        {
            var value = CleanText(element.GetAttribute(name));
            if (value is not null)
            {
                return value;
            }
        }
        return null;
    }

    private static string? CleanText(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : HtmlTextUtilities.NormalizeWhitespace(value);
}
