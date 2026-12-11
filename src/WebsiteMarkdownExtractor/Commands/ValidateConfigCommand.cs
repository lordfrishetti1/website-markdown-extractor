using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Commands;

public sealed class ValidateConfigCommand
{
    private readonly YamlConfigurationLoader _loader;
    private readonly ConfigurationValidator _validator;

    public ValidateConfigCommand()
        : this(new YamlConfigurationLoader(), new ConfigurationValidator())
    {
    }

    public ValidateConfigCommand(YamlConfigurationLoader loader, ConfigurationValidator validator)
    {
        _loader = loader;
        _validator = validator;
    }

    public int Run(string[] args, TextWriter standardOutput, TextWriter standardError)
    {
        if (args.Length != 2 || args[0] != "--config" || string.IsNullOrWhiteSpace(args[1]))
        {
            standardError.WriteLine("Usage: WebsiteMarkdownExtractor validate-config --config <path>");
            return 2;
        }

        var path = args[1];
        try
        {
            var configuration = _loader.Load(path);
            var result = _validator.Validate(configuration, path);
            if (!result.IsValid)
            {
                foreach (var diagnostic in result.Errors)
                {
                    standardError.WriteLine(diagnostic);
                }

                return 1;
            }

            standardOutput.WriteLine($"Configuration is valid: {path}");
            return 0;
        }
        catch (ConfigurationLoadException exception)
        {
            standardError.WriteLine(
                new ConfigurationDiagnostic(
                    exception.SourceName,
                    exception.Section,
                    exception.Property,
                    exception.Message));
            return 1;
        }
    }
}
