using System.Text;
using System.Text.RegularExpressions;

namespace WebsiteMarkdownExtractor.Naming;

/// <summary>
/// Sanitizes filenames to Windows compatibility standards while preserving readability and determinism.
/// </summary>
public sealed class FilenameSanitizer
{
    // Windows forbidden characters in filenames
    private static readonly HashSet<char> ForbiddenChars = new HashSet<char> { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };
    private static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    // Maximum filename length for most filesystems and Windows path constraints
    // Windows has a 260-character path limit, but we're conservative here for the filename component
    private const int MaxFilenameLength = 200;
    private const int MaxPathLength = 260;

    /// <summary>
    /// Sanitizes a title into a valid Windows filename with optional extension.
    /// </summary>
    /// <param name="title">The title to sanitize (may be empty or whitespace-only).</param>
    /// <param name="extension">Optional extension without the dot (default: "md"). Dot will be added automatically.</param>
    /// <returns>A sanitized, deterministic filename safe for Windows.</returns>
    public string SanitizeFilename(string title, string extension = "md")
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(extension);

        // Normalize the title first (remove control characters, normalize unicode)
        string normalized = NormalizeTitle(title);
        normalized = RemoveMarkdownExtension(normalized);

        // Handle empty or punctuation-only names BEFORE replacing forbidden characters
        if (string.IsNullOrWhiteSpace(normalized) || IsPunctuationOnly(normalized))
        {
            normalized = "document";
        }

        // Replace forbidden characters intelligently (preserving/adding spaces as appropriate)
        string sanitized = ReplaceForbiddenCharacters(normalized);

        // Normalize whitespace
        sanitized = NormalizeWhitespace(sanitized);

        // Remove trailing periods and spaces (Windows doesn't allow these)
        sanitized = RemoveTrailingPeriodsAndSpaces(sanitized);

        // Handle reserved names
        sanitized = HandleReservedName(sanitized);

        // Truncate if too long
        sanitized = TruncateToLength(sanitized, extension);

        // Build final filename with extension
        string filename = $"{sanitized}.{extension.TrimStart('.')}";

        return filename;
    }

    /// <summary>
    /// Removes one trailing Markdown extension from a filename or title while preserving
    /// a single .md extension at the report/output boundary.
    /// </summary>
    public static string RemoveMarkdownExtension(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value;

        var trimmed = value.Trim();
        while (trimmed.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^3].TrimEnd('.', ' ');
        }
        return trimmed;
    }

    /// <summary>
    /// Creates exactly one .md filename from a base name or existing Markdown filename.
    /// </summary>
    public static string EnsureMarkdownExtension(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "document.md";

        var baseName = RemoveMarkdownExtension(value);
        return string.IsNullOrWhiteSpace(baseName)
            ? "document.md"
            : baseName + ".md";
    }

    /// <summary>
    /// Normalizes unicode and removes control characters from input.
    /// </summary>
    private static string NormalizeTitle(string input)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        // Apply NFC normalization for consistent unicode
        string normalized = input.Normalize(NormalizationForm.FormC);

        // Remove control characters (but keep regular space)
        var sb = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
        {
            // Skip all control characters except space
            if (char.IsControl(c))
            {
                // Convert tabs and newlines to spaces for readability
                if (c == '\t' || c == '\n' || c == '\r')
                {
                    sb.Append(' ');
                }
                // Skip other control characters
                continue;
            }
            sb.Append(c);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Checks if a string contains only punctuation and whitespace (before replacement).
    /// Includes punctuation, symbols (currency, math, modifier), and forbidden chars.
    /// </summary>
    private static bool IsPunctuationOnly(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return true;

        // A string is punctuation-only if all non-whitespace characters are either:
        // - Standard punctuation (IsPunctuation)
        // - Symbol categories (CurrencySymbol, MathSymbol, ModifierSymbol)
        // - Forbidden characters
        return input.All(c =>
        {
            if (char.IsWhiteSpace(c) || ForbiddenChars.Contains(c))
                return true;

            var category = char.GetUnicodeCategory(c);
            return category == System.Globalization.UnicodeCategory.OtherPunctuation
                || category == System.Globalization.UnicodeCategory.OpenPunctuation
                || category == System.Globalization.UnicodeCategory.ClosePunctuation
                || category == System.Globalization.UnicodeCategory.DashPunctuation
                || category == System.Globalization.UnicodeCategory.ConnectorPunctuation
                || category == System.Globalization.UnicodeCategory.CurrencySymbol
                || category == System.Globalization.UnicodeCategory.ModifierSymbol
                || category == System.Globalization.UnicodeCategory.MathSymbol;
        });
    }

    /// <summary>
    /// Replaces forbidden Windows characters with hyphens to preserve readability.
    /// </summary>
    /// <summary>
    /// Replaces forbidden Windows characters with hyphens.
    /// </summary>
    private static string ReplaceForbiddenCharacters(string input)
    {
        var sb = new StringBuilder(input.Length);
        bool lastWasHyphen = false;

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            
            if (ForbiddenChars.Contains(c))
            {
                // Skip consecutive forbidden characters (only emit one hyphen)
                if (!lastWasHyphen)
                {
                    sb.Append('-');
                    lastWasHyphen = true;
                }
            }
            else
            {
                sb.Append(c);
                lastWasHyphen = false;
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Normalizes whitespace: collapses multiple spaces to single space, removes leading/trailing.
    /// </summary>
    private static string NormalizeWhitespace(string input)
    {
        // Collapse multiple consecutive spaces to single space
        string collapsed = Regex.Replace(input, @"\s+", " ");

        // Trim leading and trailing whitespace
        return collapsed.Trim();
    }

    /// <summary>
    /// Removes trailing periods and spaces (Windows forbidden at end of filename).
    /// </summary>
    private static string RemoveTrailingPeriodsAndSpaces(string input)
    {
        return input.TrimEnd('.', ' ');
    }

    /// <summary>
    /// Handles Windows reserved device names by appending "_doc" if the name matches a reserved name.
    /// </summary>
    private static string HandleReservedName(string input)
    {
        // Check if the filename (without extension) is a reserved name
        if (ReservedNames.Contains(input))
        {
            return input + "_doc";
        }

        return input;
    }

    /// <summary>
    /// Truncates filename to maximum length while preserving readability (truncate at word boundary).
    /// </summary>
    private static string TruncateToLength(string input, string extension)
    {
        // Calculate available length for filename part (accounting for dot and extension)
        int extLength = extension.Length + 1; // +1 for the dot
        int maxNameLength = Math.Min(MaxFilenameLength - extLength, MaxFilenameLength);

        if (input.Length <= maxNameLength)
            return input;

        // Try to truncate at a word boundary (space) for readability
        int truncateAt = maxNameLength;
        int lastSpace = input.LastIndexOf(' ', maxNameLength);
        
        if (lastSpace > 0)
        {
            truncateAt = lastSpace;
        }

        return input.Substring(0, truncateAt).TrimEnd();
    }

    /// <summary>
    /// Checks if a filename is safe for use on Windows (for validation/testing).
    /// </summary>
    public static bool IsSafeFilename(string filename)
    {
        if (string.IsNullOrEmpty(filename))
            return false;

        // Check for forbidden characters
        if (filename.Any(c => ForbiddenChars.Contains(c)))
            return false;

        // Extract base name without extension
        string baseName = Path.GetFileNameWithoutExtension(filename);

        // Check for reserved names
        if (ReservedNames.Contains(baseName))
            return false;

        // Check for trailing period or space in the base name (before extension)
        if (baseName.EndsWith(".") || baseName.EndsWith(" "))
            return false;

        // Check length constraints
        if (filename.Length > MaxFilenameLength)
            return false;

        return true;
    }
}
