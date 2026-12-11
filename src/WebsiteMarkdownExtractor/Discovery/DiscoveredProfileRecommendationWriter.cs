using System.Text;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Discovery;

public sealed class DiscoveredProfileRecommendationWriter
{
    private readonly DiscoveredProfileRecommendationSerializer _serializer;

    public DiscoveredProfileRecommendationWriter(
        DiscoveredProfileRecommendationSerializer? serializer = null)
    {
        _serializer = serializer ?? new DiscoveredProfileRecommendationSerializer();
    }

    public DiscoveredProfileRecommendationWriteResult Write(
        PathSafetyValidator pathSafety,
        WebsiteTemplateDiscoveryResult discovery)
    {
        ArgumentNullException.ThrowIfNull(pathSafety);
        ArgumentNullException.ThrowIfNull(discovery);

        if (discovery.Templates.Count == 0)
        {
            return new DiscoveredProfileRecommendationWriteResult(
                WasWritten: false,
                OutputPath: null,
                Message: "No recurring templates were found; no recommendation file was written.");
        }

        var websiteDirectory = discovery.Website.OutputDirectoryName;
        if (string.IsNullOrWhiteSpace(websiteDirectory) ||
            websiteDirectory is "." or ".." ||
            websiteDirectory.IndexOfAny(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }) >= 0)
        {
            throw new PathSafetyException(
                "Website output directory mapping must be a non-empty single path segment.");
        }

        var destination = Path.Combine(
            pathSafety.OutputRoot,
            websiteDirectory,
            ".extractor",
            "discovered-profiles.yaml");
        var validatedDestination = pathSafety.ValidateWriteDestination(destination);
        var parentDirectory = Path.GetDirectoryName(validatedDestination)
            ?? throw new PathSafetyException("Could not determine recommendation metadata directory.");
        Directory.CreateDirectory(parentDirectory);

        validatedDestination = pathSafety.ValidateWriteDestination(validatedDestination);
        File.WriteAllText(
            validatedDestination,
            _serializer.Serialize(discovery),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        return new DiscoveredProfileRecommendationWriteResult(
            WasWritten: true,
            OutputPath: validatedDestination,
            Message: null);
    }
}
