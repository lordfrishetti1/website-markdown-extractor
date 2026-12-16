using WebsiteMarkdownExtractor.Discovery;

namespace WebsiteMarkdownExtractor.Reporting;

public sealed record ConfidenceComponentResult(
    string Status,
    double? Confidence,
    IReadOnlyList<string> Evidence);

public sealed record ConfidenceModelResult(
    string ModelVersion,
    ConfidenceComponentResult Selection,
    ConfidenceComponentResult Boilerplate,
    ConfidenceComponentResult Completeness,
    ConfidenceComponentResult Structure,
    ConfidenceComponentResult Metadata,
    ConfidenceComponentResult Language,
    ConfidenceComponentResult Validity,
    string SelectionSource,
    string Disposition,
    string DispositionReason = "",
    string ProcessingState = "unknown");

public static class ConfidenceModelFactory
{
    public const string ModelVersion = "legacy-candidate-v1";

    public static ConfidenceComponentResult CreateCompleteness(Discovery.ContentCompletenessResult? result)
    {
        if (result is null)
        {
            return new ConfidenceComponentResult(
                "not-measured",
                null,
                Array.Empty<string>());
        }

        return new ConfidenceComponentResult(
            result.Status,
            result.RetentionRatio,
            result.Evidence);
    }

    public static ConfidenceComponentResult CreateStructure(Discovery.StructuralFidelityResult? result)
    {
        if (result is null)
        {
            return new ConfidenceComponentResult(
                "not-measured",
                null,
                Array.Empty<string>());
        }

        return new ConfidenceComponentResult(
            result.Status,
            null,
            result.Evidence);
    }

    public static ConfidenceModelResult Create(
        double? selectionConfidence,
        ContentCandidateSelectionSource selectionSource,
        PageDispositionDecisionKind disposition,
        double? metadataConfidence = null,
        double? languageConfidence = null,
        bool? outputValid = null,
        ConfidenceComponentResult? completeness = null,
        ConfidenceComponentResult? structure = null,
        string dispositionReason = "",
        string processingState = "unknown")
    {
        var selection = new ConfidenceComponentResult(
            "legacy-heuristic",
            selectionConfidence,
            Array.Empty<string>());

        var boilerplate = new ConfidenceComponentResult(
            "not-measured",
            null,
            Array.Empty<string>());

        completeness ??= new ConfidenceComponentResult(
            "not-measured",
            null,
            Array.Empty<string>());

        structure ??= new ConfidenceComponentResult(
            "not-measured",
            null,
            Array.Empty<string>());

        var metadata = new ConfidenceComponentResult(
            "separate",
            metadataConfidence,
            Array.Empty<string>());

        var language = new ConfidenceComponentResult(
            "separate",
            languageConfidence,
            Array.Empty<string>());

        var validity = new ConfidenceComponentResult(
            outputValid is null ? "not-measured" : "measured",
            outputValid is null ? null : (outputValid.Value ? 1.0 : 0.0),
            Array.Empty<string>());

        return new ConfidenceModelResult(
            ModelVersion,
            selection,
            boilerplate,
            completeness,
            structure,
            metadata,
            language,
            validity,
            selectionSource.ToString(),
            disposition.ToString(),
            dispositionReason,
            processingState);
    }
}
