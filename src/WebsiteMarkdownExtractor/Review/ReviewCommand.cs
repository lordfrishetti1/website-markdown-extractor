using System.Security.Cryptography;
using WebsiteMarkdownExtractor.Configuration;

namespace WebsiteMarkdownExtractor.Review;

public sealed class ReviewCommand
{
    public async Task<int> RunAsync(
        string[] args,
        TextWriter standardOutput,
        TextWriter standardError,
        CancellationToken cancellationToken = default)
    {
        string manifestPath = Path.Combine(
            Directory.GetCurrentDirectory(),
            "docs",
            "Confidence-Calibration-Sample-v1.1.json");
        string? configPath = null;
        string? reviewDirectory = null;
        var port = 43120;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--manifest" when i + 1 < args.Length:
                    manifestPath = Path.GetFullPath(args[++i]);
                    break;
                case "--config" when i + 1 < args.Length:
                    configPath = Path.GetFullPath(args[++i]);
                    break;
                case "--reviews" when i + 1 < args.Length:
                    reviewDirectory = Path.GetFullPath(args[++i]);
                    break;
                case "--port" when i + 1 < args.Length &&
                                  int.TryParse(args[++i], out port):
                    break;
                default:
                    standardError.WriteLine(
                        "Usage: WebsiteMarkdownExtractor review [--manifest <path>] [--config <path>] [--reviews <path>] [--port <port>]");
                    return 2;
            }
        }

        ExtractorConfiguration? configuration = null;
        if (configPath is not null)
        {
            if (!File.Exists(configPath))
            {
                standardError.WriteLine($"Configuration file not found: {configPath}");
                return 1;
            }

            try
            {
                configuration = new YamlConfigurationLoader().Load(configPath);
            }
            catch (ConfigurationLoadException exception)
            {
                standardError.WriteLine(exception.Message);
                return 1;
            }
        }

        if (!File.Exists(manifestPath))
        {
            standardError.WriteLine($"Calibration manifest not found: {manifestPath}");
            return 1;
        }

        var manifest = ReviewManifestLoader.Load(manifestPath);
        if (manifest.Rows.Count == 0)
        {
            standardError.WriteLine("Calibration manifest contains no review rows.");
            return 1;
        }

        reviewDirectory ??= Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WebsiteMarkdownExtractor",
            "calibration-reviews");

        var storage = new ReviewStorage(reviewDirectory);
        var preview = new ReviewPreviewService(configuration);
        var configFingerprint = configPath is not null && File.Exists(configPath)
            ? Convert.ToHexString(SHA256.HashData(
                await File.ReadAllBytesAsync(configPath, cancellationToken))).ToLowerInvariant()
            : new string('0', 64);

        var server = new ReviewHttpServer(
            manifest,
            storage,
            preview,
            configFingerprint,
            "1.1");

        if (port is < 1024 or > 65535)
        {
            standardError.WriteLine("Port must be between 1024 and 65535.");
            return 2;
        }

        await server.StartAsync(port, cancellationToken);
        var url = $"http://127.0.0.1:{port}/";
        standardOutput.WriteLine($"Review interface: {url}");
        standardOutput.WriteLine($"Review records: {reviewDirectory}");
        standardOutput.WriteLine("Default view: tuning samples only.");
        standardOutput.WriteLine("Press Ctrl+C to stop.");

        try
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            server.Stop();
        }

        return 0;
    }
}
