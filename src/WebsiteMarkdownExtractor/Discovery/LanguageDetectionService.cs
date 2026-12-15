using AngleSharp.Dom;
using System.Globalization;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class LanguageDetectionService
{
    private static readonly string[] EnglishWords =
    {
        "the", "and", "of", "to", "in", "a", "is", "that", "for", "with",
        "as", "was", "by", "on", "this", "from", "or", "be", "are", "at",
        "he", "she", "we", "they", "his", "her", "our", "have", "had"
    };

    public LanguageClassificationResult Detect(IDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var evidence = new List<LanguageEvidence>();
        var text = HtmlTextUtilities.GetVisibleText(
            document.Body ?? document.DocumentElement as IElement);
        if (string.IsNullOrWhiteSpace(text))
        {
            evidence.Add(new LanguageEvidence(
                "empty-content",
                "No meaningful visible text was available for language detection.",
                1));
            return new LanguageClassificationResult
            {
                PrimaryLanguage = DetectedPrimaryLanguage.Unknown,
                IsMixed = false,
                Confidence = 0,
                RequiresReview = true,
                Evidence = evidence
            };
        }

        var htmlLang = document.DocumentElement?.GetAttribute("lang")?.Trim();
        if (!string.IsNullOrWhiteSpace(htmlLang))
        {
            var normalized = htmlLang.Split('-', '_')[0].ToLowerInvariant();
            var mapped = normalized switch
            {
                "en" => DetectedPrimaryLanguage.English,
                "el" or "grc" => DetectedPrimaryLanguage.Greek,
                "he" or "iw" => DetectedPrimaryLanguage.Hebrew,
                "ar" => DetectedPrimaryLanguage.Arabic,
                "ru" or "uk" or "be" or "bg" or "sr" or "mk" => DetectedPrimaryLanguage.Cyrillic,
                "zh" or "ja" or "ko" => DetectedPrimaryLanguage.Cjk,
                _ => DetectedPrimaryLanguage.Unknown
            };
            if (mapped != DetectedPrimaryLanguage.Unknown)
            {
                evidence.Add(new LanguageEvidence(
                    "html-lang",
                    $"The HTML lang attribute declared '{htmlLang}'.",
                    0.35));
            }
        }

        var englishWords = CountEnglishWords(text);
        var greek = CountUnicode(text, c => c >= '\u0370' && c <= '\u03ff');
        var hebrew = CountUnicode(text, c => c >= '\u0590' && c <= '\u05ff');
        var arabic = CountUnicode(text, c => c >= '\u0600' && c <= '\u06ff');
        var cyrillic = CountUnicode(text, c => c >= '\u0400' && c <= '\u04ff');
        var cjk = CountUnicode(text, c => c >= '\u2e80' && c <= '\u9fff');

        var counts = new Dictionary<DetectedPrimaryLanguage, int>
        {
            [DetectedPrimaryLanguage.Greek] = greek,
            [DetectedPrimaryLanguage.Hebrew] = hebrew,
            [DetectedPrimaryLanguage.Arabic] = arabic,
            [DetectedPrimaryLanguage.Cyrillic] = cyrillic,
            [DetectedPrimaryLanguage.Cjk] = cjk
        };
        var strongestScript = counts
            .Where(pair => pair.Value > 0)
            .OrderByDescending(pair => pair.Value)
            .Select(pair => pair.Key)
            .Cast<DetectedPrimaryLanguage?>()
            .FirstOrDefault();
        var latinLetters = text.Count(char.IsLetter) -
                           greek - hebrew - arabic - cyrillic - cjk;
        var englishWeight = englishWords * 1.0 + Math.Max(0, latinLetters - englishWords) * 0.02;

        evidence.Add(new LanguageEvidence(
            "text-words",
            $"Meaningful text contains {englishWords} recognizable English function words.",
            Math.Min(1, englishWords / 20.0)));
        if (strongestScript is not null)
        {
            evidence.Add(new LanguageEvidence(
                $"non-latin-{strongestScript}",
                $"Meaningful text contains a substantial {strongestScript} script sample.",
                Math.Min(1, counts[strongestScript.Value] / 40.0)));
        }

        if (strongestScript is not null &&
            counts[strongestScript.Value] >= 20 &&
            englishWords >= 3)
        {
            return new LanguageClassificationResult
            {
                PrimaryLanguage = DetectedPrimaryLanguage.Mixed,
                IsMixed = true,
                Confidence = 0.78,
                RequiresReview = true,
                Evidence = evidence
            };
        }

        if (strongestScript is not null &&
            counts[strongestScript.Value] > englishWords &&
            counts[strongestScript.Value] >= 20)
        {
            return new LanguageClassificationResult
            {
                PrimaryLanguage = strongestScript.Value,
                IsMixed = false,
                Confidence = 0.82,
                RequiresReview = false,
                Evidence = evidence
            };
        }

        if (englishWords >= 5 || htmlLang?.StartsWith("en", StringComparison.OrdinalIgnoreCase) == true)
        {
            return new LanguageClassificationResult
            {
                PrimaryLanguage = DetectedPrimaryLanguage.English,
                IsMixed = false,
                Confidence = englishWords >= 10 ? 0.92 : 0.72,
                RequiresReview = englishWords < 5,
                Evidence = evidence
            };
        }

        return new LanguageClassificationResult
        {
            PrimaryLanguage = DetectedPrimaryLanguage.Unknown,
            IsMixed = false,
            Confidence = 0,
            RequiresReview = true,
            Evidence = evidence
        };
    }

    private static int CountEnglishWords(string text)
    {
        var words = text
            .ToLowerInvariant()
            .Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return words.Count(word =>
        {
            var normalized = new string(word
                .Where(char.IsLetterOrDigit)
                .ToArray());
            return EnglishWords.Contains(normalized, StringComparer.Ordinal);
        });
    }

    private static int CountUnicode(string text, Func<char, bool> predicate) =>
        text.Count(predicate);
}
