using System.Text;
using YamlDotNet.RepresentationModel;
using WebsiteMarkdownExtractor.Manifests;
using WebsiteMarkdownExtractor.Naming;

namespace WebsiteMarkdownExtractor.Safety;

public sealed class OutputOwnershipVerifier
{
    private readonly PathSafetyValidator _pathSafety;

    public OutputOwnershipVerifier(PathSafetyValidator pathSafety)
    {
        _pathSafety = pathSafety ?? throw new ArgumentNullException(nameof(pathSafety));
    }

    public OutputOwnershipResult Verify(
        string destinationPath,
        PerSiteManifestPageEntry? manifestEntry,
        string? expectedSourceSite,
        string? expectedSourceHtml,
        string? expectedRelativeOutputPath)
    {
        var safeDestination = _pathSafety.ValidateWriteDestination(destinationPath);

        if (!File.Exists(safeDestination))
        {
            return new OutputOwnershipResult(
                OutputOwnershipStatus.NewOutput,
                true,
                "Destination does not exist.");
        }

        if (manifestEntry is not null)
        {
            var manifestSourceSite = manifestEntry.SourceSite?.Trim();
            var manifestSourceHtml = FrontmatterWriter.NormalizeSourceHtmlPath(manifestEntry.SourceHtml ?? string.Empty);
            var manifestRelativePath = NormalizeForwardSlashes(manifestEntry.RelativeOutputPath);

            if (!string.Equals(manifestSourceSite, expectedSourceSite, StringComparison.Ordinal))
                return new OutputOwnershipResult(OutputOwnershipStatus.ManifestMismatch, false, "Manifest source_site does not match the planned identity.");

            if (!string.Equals(manifestSourceHtml, NormalizeForwardSlashes(expectedSourceHtml ?? string.Empty), StringComparison.Ordinal))
                return new OutputOwnershipResult(OutputOwnershipStatus.ManifestMismatch, false, "Manifest source_html does not match the planned identity.");

            if (!string.Equals(manifestRelativePath, NormalizeForwardSlashes(expectedRelativeOutputPath ?? string.Empty), StringComparison.OrdinalIgnoreCase))
                return new OutputOwnershipResult(OutputOwnershipStatus.ExpectedPathMismatch, false, "Manifest output path does not match the planned destination.");

            var manifestDestination = Path.Combine(
                _pathSafety.OutputRoot,
                manifestEntry.RelativeOutputPath.Replace('/', Path.DirectorySeparatorChar));
            var canonicalManifestDestination = _pathSafety.ValidateWriteDestination(manifestDestination);
            if (!PathsEqual(canonicalManifestDestination, safeDestination))
                return new OutputOwnershipResult(OutputOwnershipStatus.ExpectedPathMismatch, false, "Manifest destination does not resolve to the requested destination.");
        }

        var bytes = File.ReadAllBytes(safeDestination);
        var text = Encoding.UTF8.GetString(bytes);
        var frontmatter = ReadFrontmatter(text);

        if (frontmatter is null)
        {
            return new OutputOwnershipResult(
                OutputOwnershipStatus.FrontmatterMismatch,
                false,
                "Existing output is not owned by the extractor because its frontmatter is missing.");
        }

        if (!frontmatter.TryGetValue("source_site", out var actualSourceSite) ||
            !frontmatter.TryGetValue("source_html", out var actualSourceHtml))
        {
            return new OutputOwnershipResult(
                OutputOwnershipStatus.FrontmatterMismatch,
                false,
                "Existing output frontmatter is missing source provenance.");
        }

        if (!string.Equals(actualSourceSite, expectedSourceSite, StringComparison.Ordinal) ||
            !string.Equals(actualSourceHtml, NormalizeForwardSlashes(expectedSourceHtml ?? string.Empty), StringComparison.Ordinal))
        {
            return new OutputOwnershipResult(
                OutputOwnershipStatus.ProvenanceMismatch,
                false,
                "Existing output belongs to different source provenance.");
        }

        if (!frontmatter.TryGetValue("output_fingerprint", out var frontmatterFingerprint))
        {
            return new OutputOwnershipResult(
                OutputOwnershipStatus.OutputFingerprintMismatch,
                false,
                "Existing output frontmatter is missing its output fingerprint.");
        }

        var actualFingerprint = ComputeOutputFingerprint(bytes);
        if (manifestEntry is not null)
        {
            if (!string.Equals(manifestEntry.OutputFingerprint, actualFingerprint, StringComparison.OrdinalIgnoreCase))
            {
                return new OutputOwnershipResult(
                    OutputOwnershipStatus.OutputFingerprintMismatch,
                    false,
                    "Existing output has been modified or its fingerprint does not match the manifest.");
            }

            if (!string.Equals(manifestEntry.OutputFingerprint, frontmatterFingerprint, StringComparison.OrdinalIgnoreCase))
            {
                return new OutputOwnershipResult(
                    OutputOwnershipStatus.ManifestMismatch,
                    false,
                    "Manifest and frontmatter output fingerprints do not match.");
            }
        }
        else if (frontmatterFingerprint.Length != 64 ||
                 !frontmatterFingerprint.All(character => char.IsAsciiHexDigit(character)))
        {
            return new OutputOwnershipResult(
                OutputOwnershipStatus.OutputFingerprintMismatch,
                false,
                "Existing output frontmatter contains an invalid output fingerprint.");
        }

        return new OutputOwnershipResult(
            OutputOwnershipStatus.OwnedAndMatched,
            true,
            "Existing output is owned and matches provenance and fingerprints.");
    }

    private static Dictionary<string, string>? ReadFrontmatter(string text)
    {
        if (text.Length < 4 || !text.StartsWith("---", StringComparison.Ordinal))
            return null;

        var firstLineEnd = text.IndexOf('\n');
        if (firstLineEnd < 0)
            return null;

        var closingStart = text.IndexOf("\n---", firstLineEnd + 1, StringComparison.Ordinal);
        if (closingStart < 0)
            return null;

        var yaml = text[(firstLineEnd + 1)..closingStart].Trim();
        if (string.IsNullOrWhiteSpace(yaml))
            return null;

        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(yaml));
            if (stream.Documents.Count != 1 ||
                stream.Documents[0].RootNode is not YamlMappingNode mapping)
                return null;

            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in mapping.Children)
            {
                if (pair.Key is YamlScalarNode key && pair.Value is YamlScalarNode value)
                    result[key.Value ?? string.Empty] = value.Value ?? string.Empty;
            }

            return result;
        }
        catch (YamlDotNet.Core.YamlException)
        {
            return null;
        }
    }

    private static string NormalizeForwardSlashes(string path) =>
        (path ?? string.Empty).Replace('\\', '/').TrimStart('/');

    private static string ComputeOutputFingerprint(byte[] bytes)
    {
        var text = Encoding.UTF8.GetString(bytes);
        if (text.StartsWith("---", StringComparison.Ordinal))
        {
            var firstLineEnd = text.IndexOf('\n');
            var closingStart = firstLineEnd >= 0
                ? text.IndexOf("\n---", firstLineEnd + 1, StringComparison.Ordinal)
                : -1;
            if (closingStart >= 0)
            {
                var bodyStart = closingStart + 4;
                if (bodyStart < text.Length && text[bodyStart] == '\r')
                    bodyStart++;
                if (bodyStart < text.Length && text[bodyStart] == '\n')
                    bodyStart++;
                text = bodyStart < text.Length ? text[bodyStart..] : string.Empty;
            }
        }

        return FingerprintHelper.ComputeFullFingerprint(text);
    }

    private static bool PathsEqual(string left, string right) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(left),
            Path.TrimEndingDirectorySeparator(right),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
