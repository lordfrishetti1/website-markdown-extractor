using WebsiteMarkdownExtractor.Commands;

namespace WebsiteMarkdownExtractor;

public static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 1 &&
            (args[0] == "--help" || args[0] == "-h" || args[0] == "help"))
        {
            Console.WriteLine("Website Markdown Extractor");
            Console.WriteLine("Commands:");
            Console.WriteLine("  analyze --source <path> --config <path>");
            Console.WriteLine("  dry-run --source <path> --output <path> --config <path>");
            Console.WriteLine("  extract --source <path> --output <path> --config <path>");
            Console.WriteLine("  explain --source <path> --config <path> --page <path>");
            Console.WriteLine("  validate-config --config <path>");
            Console.WriteLine("  review [--manifest <path>] [--config <path>] [--reviews <path>] [--port <port>]");
            return 0;
        }

        if (args.Length == 1 &&
            (args[0] == "--version" || args[0] == "-v"))
        {
            Console.WriteLine("WebsiteMarkdownExtractor 1.1");
            return 0;
        }

        if (args.Length > 0 && string.Equals(args[0], "extract", StringComparison.OrdinalIgnoreCase))
        {
            return new ExtractCommand().RunAsync(
                args[1..],
                Console.Out,
                Console.Error).GetAwaiter().GetResult();
        }
        if (args.Length > 0 && string.Equals(args[0], "explain", StringComparison.OrdinalIgnoreCase))
        {
            return new ExplainCommand().RunAsync(
                args[1..],
                Console.Out,
                Console.Error).GetAwaiter().GetResult();
        }

        if (args.Length > 0 && string.Equals(args[0], "dry-run", StringComparison.OrdinalIgnoreCase))
        {
            return new DryRunCommand().RunAsync(
                args[1..],
                Console.Out,
                Console.Error).GetAwaiter().GetResult();
        }

        if (args.Length > 0 && string.Equals(args[0], "analyze", StringComparison.OrdinalIgnoreCase))
        {
            return new AnalyzeCommand().RunAsync(
                args[1..],
                Console.Out,
                Console.Error).GetAwaiter().GetResult();
        }

        if (args.Length > 0 && string.Equals(args[0], "validate-config", StringComparison.OrdinalIgnoreCase))
        {
            return new ValidateConfigCommand().Run(args[1..], Console.Out, Console.Error);
        }

        if (args.Length > 0 && string.Equals(args[0], "review", StringComparison.OrdinalIgnoreCase))
        {
            return new Review.ReviewCommand().RunAsync(
                args[1..],
                Console.Out,
                Console.Error).GetAwaiter().GetResult();
        }

        if (args.Length > 0)
        {
            Console.Error.WriteLine($"Unknown command: {args[0]}");
            Console.Error.WriteLine("Use --help to list available commands.");
            return 2;
        }

        Console.WriteLine("WebsiteMarkdownExtractor 1.1");
        Console.WriteLine("Use --help to list available commands.");
        return 0;
    }
}
