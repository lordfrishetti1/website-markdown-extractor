using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using AngleSharp.Text;
using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class HtmlDocumentLoader
{
    private const int MetadataPreludeLength = 1024;

    private static readonly Regex CharsetParameterPattern = new(
        @"charset\s*=\s*[""']?\s*([^;\s""']+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public async Task<HtmlDocumentLoadResult> LoadAsync(
        DiscoveredHtmlFile file,
        DiscoveredWebsite website,
        ExtractorConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(website);

        if (!file.IsReadable)
        {
            var reason = file.FailureReason ?? "The HTML file was not readable during discovery.";
            return Failure(file.SourceRelativePath, new[]
            {
                new HtmlDecodingDiagnostic(
                    $"Could not load HTML file: {reason}",
                    IsError: true,
                    RequiresReview: true)
            }, file.AbsolutePath);
        }

        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(file.AbsolutePath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return Failure(file.SourceRelativePath, new[]
            {
                new HtmlDecodingDiagnostic(
                    $"Could not read HTML file: {exception.Message}",
                    IsError: true,
                    RequiresReview: true)
            }, file.AbsolutePath);
        }

        return await LoadBytesAsync(file, website, bytes, configuration, cancellationToken).ConfigureAwait(false);
    }

    public async Task<HtmlDocumentLoadResult> LoadBytesAsync(
        DiscoveredHtmlFile file,
        DiscoveredWebsite website,
        byte[] bytes,
        ExtractorConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(website);
        ArgumentNullException.ThrowIfNull(bytes);

        var diagnostics = new List<HtmlDecodingDiagnostic>();
        if (!file.IsReadable)
        {
            var reason = file.FailureReason ?? "The HTML file was not readable during discovery.";
            diagnostics.Add(new HtmlDecodingDiagnostic(
                $"Could not load HTML file: {reason}",
                IsError: true,
                RequiresReview: true));
            return Failure(file.SourceRelativePath, diagnostics, file.AbsolutePath);
        }

        var byteOrderMark = DetectByteOrderMark(bytes);
        var metadata = byteOrderMark is null ? DetectHtmlMetadataEncoding(bytes) : null;
        Encoding? selectedEncoding = byteOrderMark?.Encoding;
        HtmlEncodingSource? source = byteOrderMark is null
            ? null
            : HtmlEncodingSource.ByteOrderMark;
        string? declaredEncoding = null;
        var usedFallback = false;

        if (selectedEncoding is null && metadata is not null)
        {
            declaredEncoding = metadata.Value.EncodingName;
            if (TryResolveEncoding(declaredEncoding, out var metadataEncoding))
            {
                selectedEncoding = metadataEncoding;
                source = metadata.Value.Source;
            }
            else
            {
                diagnostics.Add(new HtmlDecodingDiagnostic(
                    $"HTML declares unsupported encoding '{declaredEncoding}'; configured fallbacks or parser detection will be used.",
                    IsError: false,
                    RequiresReview: true));
            }
        }

        if (selectedEncoding is null)
        {
            var fallback = ResolveConfiguredFallback(configuration, website, diagnostics);
            if (fallback is not null)
            {
                selectedEncoding = fallback.Value.Encoding;
                source = fallback.Value.Source;
                usedFallback = true;
            }
        }

        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var parser = new HtmlParser();
            var document = await parser.ParseDocumentAsync(
                stream,
                HtmlStreamSourceMode.Buffered,
                selectedEncoding,
                cancellationToken).ConfigureAwait(false);
            var actualEncodingName = document.CharacterSet;
            if (!TryResolveEncoding(actualEncodingName, out var actualEncoding))
            {
                diagnostics.Add(new HtmlDecodingDiagnostic(
                    $"The HTML parser reported unsupported encoding '{actualEncodingName}'.",
                    IsError: true,
                    RequiresReview: true));
                return Failure(file.SourceRelativePath, diagnostics, file.AbsolutePath);
            }

            var text = document.Source.Text;
            var replacementCount = text.Count(character => character == '\uFFFD');
            if (replacementCount > 0)
            {
                diagnostics.Add(new HtmlDecodingDiagnostic(
                    $"HTML decoding produced {replacementCount} replacement character(s) using {actualEncodingName}.",
                    IsError: false,
                    RequiresReview: true));
            }

            return new HtmlDocumentLoadResult(
                file.SourceRelativePath,
                text,
                document,
                new HtmlEncodingEvidence(
                    actualEncoding.WebName,
                    source ?? HtmlEncodingSource.ParserDetected,
                    usedFallback,
                    declaredEncoding),
                replacementCount,
                diagnostics,
                file.AbsolutePath);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            diagnostics.Add(new HtmlDecodingDiagnostic(
                $"Could not parse HTML using the detected encoding: {exception.Message}",
                IsError: true,
                RequiresReview: true));
            return Failure(file.SourceRelativePath, diagnostics, file.AbsolutePath);
        }
    }

    private static (Encoding Encoding, string Name, HtmlEncodingSource Source)? ResolveConfiguredFallback(
        ExtractorConfiguration? configuration,
        DiscoveredWebsite website,
        ICollection<HtmlDecodingDiagnostic> diagnostics)
    {
        var fallbacks = configuration?.EncodingFallbacks;
        if (configuration is not null && fallbacks is null)
        {
            diagnostics.Add(new HtmlDecodingDiagnostic(
                "Encoding fallback settings are missing from the supplied configuration.",
                IsError: true,
                RequiresReview: true));
            return null;
        }

        if (fallbacks is not null && fallbacks.Websites is null)
        {
            diagnostics.Add(new HtmlDecodingDiagnostic(
                "Website encoding fallback settings are missing from the supplied configuration.",
                IsError: true,
                RequiresReview: true));
        }

        var websiteFallback = FindWebsiteFallback(fallbacks?.Websites, website);
        if (websiteFallback is not null)
        {
            if (TryResolveEncoding(websiteFallback.Value.Value, out var encoding))
            {
                return (encoding, websiteFallback.Value.Value, HtmlEncodingSource.WebsiteFallback);
            }

            diagnostics.Add(new HtmlDecodingDiagnostic(
                $"Configured website encoding fallback '{websiteFallback.Value.Value}' is unsupported.",
                IsError: true,
                RequiresReview: true));
        }

        if (!string.IsNullOrWhiteSpace(fallbacks?.Global))
        {
            if (TryResolveEncoding(fallbacks.Global, out var globalEncoding))
            {
                return (globalEncoding, fallbacks.Global, HtmlEncodingSource.GlobalFallback);
            }

            diagnostics.Add(new HtmlDecodingDiagnostic(
                $"Configured global encoding fallback '{fallbacks.Global}' is unsupported.",
                IsError: true,
                RequiresReview: true));
        }

        return null;
    }

    private static KeyValuePair<string, string>? FindWebsiteFallback(
        IReadOnlyDictionary<string, string>? fallbacks,
        DiscoveredWebsite website)
    {
        if (fallbacks is null || fallbacks.Count == 0)
        {
            return null;
        }

        var identifiers = new[]
            {
                website.ConfiguredWebsiteName,
                website.Name,
                website.OutputDirectoryName
            }
            .Concat(website.Hostnames.OrderBy(hostname => hostname, StringComparer.OrdinalIgnoreCase))
            .Concat(website.SourceDirectories);

        foreach (var identifier in identifiers.Where(identifier => !string.IsNullOrWhiteSpace(identifier)))
        {
            var match = fallbacks.FirstOrDefault(item =>
                string.Equals(item.Key, identifier, StringComparison.OrdinalIgnoreCase));
            if (match.Key is not null)
            {
                return match;
            }
        }

        return null;
    }

    private static (string EncodingName, HtmlEncodingSource Source)? DetectHtmlMetadataEncoding(byte[] bytes)
    {
        if (bytes.Length == 0)
        {
            return null;
        }

        var prefixLength = Math.Min(bytes.Length, MetadataPreludeLength);
        var latin1Prelude = Encoding.Latin1.GetString(bytes, 0, prefixLength);
        var document = new HtmlParser().ParseDocument(latin1Prelude);
        foreach (var meta in document.QuerySelectorAll("meta"))
        {
            var charset = meta.GetAttribute("charset")?.Trim();
            if (!string.IsNullOrWhiteSpace(charset))
            {
                return (charset, HtmlEncodingSource.MetaCharset);
            }

            if (!string.Equals(
                    meta.GetAttribute("http-equiv")?.Trim(),
                    "content-type",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var content = meta.GetAttribute("content");
            if (string.IsNullOrWhiteSpace(content))
            {
                continue;
            }

            var match = CharsetParameterPattern.Match(content);
            if (match.Success)
            {
                return (match.Groups[1].Value, HtmlEncodingSource.HttpEquivMeta);
            }
        }

        return null;
    }

    private static (Encoding Encoding, int Length)? DetectByteOrderMark(byte[] bytes)
    {
        if (bytes.AsSpan().StartsWith(new byte[] { 0x00, 0x00, 0xFE, 0xFF }))
        {
            return (new UTF32Encoding(bigEndian: true, byteOrderMark: true, throwOnInvalidCharacters: false), 4);
        }

        if (bytes.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE, 0x00, 0x00 }))
        {
            return (new UTF32Encoding(bigEndian: false, byteOrderMark: true, throwOnInvalidCharacters: false), 4);
        }

        if (bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
        {
            return (new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), 3);
        }

        if (bytes.AsSpan().StartsWith(new byte[] { 0xFE, 0xFF }))
        {
            return (new UnicodeEncoding(bigEndian: true, byteOrderMark: true, throwOnInvalidBytes: false), 2);
        }

        if (bytes.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE }))
        {
            return (new UnicodeEncoding(bigEndian: false, byteOrderMark: true, throwOnInvalidBytes: false), 2);
        }

        return null;
    }

    private static bool TryResolveEncoding(string? label, out Encoding encoding)
    {
        encoding = Encoding.UTF8;
        if (string.IsNullOrWhiteSpace(label) || !TextEncoding.IsSupported(label))
        {
            return false;
        }

        var resolved = TextEncoding.Resolve(label);
        if (resolved is null)
        {
            return false;
        }

        encoding = resolved;
        return true;
    }

    private static HtmlDocumentLoadResult Failure(
        string sourceRelativePath,
        IReadOnlyList<HtmlDecodingDiagnostic> diagnostics,
        string? absoluteSourcePath = null) =>
        new(
            sourceRelativePath,
            htmlText: null,
            document: null,
            encodingEvidence: null,
            replacementCharacterCount: 0,
            diagnostics,
            absoluteSourcePath);
}
