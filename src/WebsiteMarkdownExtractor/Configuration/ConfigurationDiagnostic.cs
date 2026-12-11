namespace WebsiteMarkdownExtractor.Configuration;

public sealed record ConfigurationDiagnostic(string File, string Section, string Property, string Reason)
{
    public override string ToString() => $"{File}: {Section}.{Property}: {Reason}";
}

public sealed class ConfigurationValidationResult
{
    public IReadOnlyList<ConfigurationDiagnostic> Errors { get; }
    public bool IsValid => Errors.Count == 0;

    internal ConfigurationValidationResult(IReadOnlyList<ConfigurationDiagnostic> errors) =>
        Errors = errors;
}
