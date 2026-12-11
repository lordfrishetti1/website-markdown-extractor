namespace WebsiteMarkdownExtractor.Configuration;

public sealed class ConfigurationLoadException : Exception
{
    public string SourceName { get; }
    public string Section { get; }
    public string Property { get; }

    public ConfigurationLoadException(string sourceName, string message)
        : this(sourceName, "configuration", "yaml", message)
    {
    }

    public ConfigurationLoadException(string sourceName, string message, Exception innerException)
        : this(sourceName, "configuration", "yaml", message, innerException)
    {
    }

    public ConfigurationLoadException(string sourceName, string section, string property, string message)
        : base(message)
    {
        SourceName = sourceName;
        Section = section;
        Property = property;
    }

    public ConfigurationLoadException(
        string sourceName,
        string section,
        string property,
        string message,
        Exception innerException)
        : base(message, innerException)
    {
        SourceName = sourceName;
        Section = section;
        Property = property;
    }
}
