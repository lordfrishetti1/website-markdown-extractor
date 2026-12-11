using WebsiteMarkdownExtractor.Commands;

namespace WebsiteMarkdownExtractor;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length > 0 && string.Equals(args[0], "validate-config", StringComparison.OrdinalIgnoreCase))
        {
            return new ValidateConfigCommand().Run(args[1..], Console.Out, Console.Error);
        }

        if (args.Length > 0)
        {
            Console.Error.WriteLine("Only the validate-config command is currently available.");
            return 2;
        }

        Console.WriteLine("WebsiteMarkdownExtractor scaffold. No extraction commands are implemented yet.");
        return 0;
    }
}
