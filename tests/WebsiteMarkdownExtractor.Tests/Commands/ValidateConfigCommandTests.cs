using WebsiteMarkdownExtractor.Commands;

namespace WebsiteMarkdownExtractor.Tests.Commands;

public sealed class ValidateConfigCommandTests
{
    [Fact]
    public void ValidatesAConfigFileWithoutModifyingItOrCreatingOutput()
    {
        using var fixture = new ConfigFileFixture(ValidConfiguration);
        var originalBytes = File.ReadAllBytes(fixture.Path);
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = new ValidateConfigCommand().Run(
            new[] { "--config", fixture.Path },
            output,
            error);

        Assert.Equal(0, exitCode);
        Assert.Contains("Configuration is valid", output.ToString());
        Assert.Empty(error.ToString());
        Assert.Equal(originalBytes, File.ReadAllBytes(fixture.Path));
        Assert.Single(Directory.GetFiles(fixture.Directory));
    }

    [Fact]
    public void ReportsValidationErrorsAndReturnsNonzero()
    {
        using var fixture = new ConfigFileFixture(ValidConfiguration.Replace(
            "outputMode: flat-per-site",
            "outputMode: invalid"));
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = new ValidateConfigCommand().Run(
            new[] { "--config", fixture.Path },
            output,
            error);

        Assert.Equal(1, exitCode);
        Assert.Empty(output.ToString());
        Assert.Contains($"{fixture.Path}: defaults.outputMode:", error.ToString());
        Assert.Single(Directory.GetFiles(fixture.Directory));
    }

    [Fact]
    public void ReportsYamlLoadErrorsWithFileSectionAndProperty()
    {
        using var fixture = new ConfigFileFixture("configVersion: [");
        var error = new StringWriter();

        var exitCode = new ValidateConfigCommand().Run(
            new[] { "--config", fixture.Path },
            new StringWriter(),
            error);

        Assert.Equal(1, exitCode);
        Assert.Contains($"{fixture.Path}: document.syntax:", error.ToString());
    }

    [Fact]
    public void RejectsInvalidCommandArgumentsWithUsage()
    {
        var error = new StringWriter();

        var exitCode = new ValidateConfigCommand().Run(
            new[] { "--source", "archive" },
            new StringWriter(),
            error);

        Assert.Equal(2, exitCode);
        Assert.Contains("validate-config --config <path>", error.ToString());
    }

    private sealed class ConfigFileFixture : IDisposable
    {
        public string Directory { get; } =
            System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"WebsiteMarkdownExtractor.CommandTests-{Guid.NewGuid():N}");
        public string Path => System.IO.Path.Combine(Directory, "extractor.yaml");

        public ConfigFileFixture(string content)
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(Path, content);
        }

        public void Dispose()
        {
            if (System.IO.Directory.Exists(Directory))
            {
                System.IO.Directory.Delete(Directory, recursive: true);
            }
        }
    }

    private const string ValidConfiguration = """
        configVersion: 1
        defaults:
          outputMode: flat-per-site
        websites:
          - name: church.org
            match:
              sourceDirectories:
                - church.org
            output:
              directoryName: church.org
        """;
}
