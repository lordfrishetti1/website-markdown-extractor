using System.Text;
using WebsiteMarkdownExtractor.Naming;

namespace WebsiteMarkdownExtractor.Safety;

public sealed record AtomicWriteResult(
    string DestinationPath,
    string OutputFingerprint,
    bool WasWritten);

public sealed class AtomicOutputWriter
{
    public const string TemporaryFilePrefix = ".website-markdown-extractor-";
    public const string TemporaryFileSuffix = ".tmp";

    private readonly PathSafetyValidator _pathSafety;

    public AtomicOutputWriter(PathSafetyValidator pathSafety)
    {
        _pathSafety = pathSafety ?? throw new ArgumentNullException(nameof(pathSafety));
    }

    public AtomicWriteResult WriteUtf8Text(string destinationPath, string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(content);
        return WriteBytes(destinationPath, bytes);
    }

    public AtomicWriteResult WriteBytes(string destinationPath, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var destination = _pathSafety.ValidateWriteDestination(destinationPath);
        var parentDirectory = Path.GetDirectoryName(destination)
            ?? throw new PathSafetyException("Could not determine the write destination directory.");

        Directory.CreateDirectory(parentDirectory);
        destination = _pathSafety.ValidateWriteDestination(destination);

        var tempPath = Path.Combine(
            parentDirectory,
            TemporaryFilePrefix + Guid.NewGuid().ToString("N") + TemporaryFileSuffix);
        tempPath = _pathSafety.ValidateWriteDestination(tempPath);

        try
        {
            using (var stream = new FileStream(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                4096,
                FileOptions.WriteThrough))
            {
                stream.Write(content, 0, content.Length);
                stream.Flush(flushToDisk: true);
            }

            var writtenBytes = File.ReadAllBytes(tempPath);
            if (!writtenBytes.AsSpan().SequenceEqual(content))
                throw new IOException("The temporary file did not match the complete content that was generated.");

            tempPath = _pathSafety.ValidateWriteDestination(tempPath);
            destination = _pathSafety.ValidateWriteDestination(destination);

            if (File.Exists(destination))
            {
                File.Replace(tempPath, destination, null, true);
            }
            else
            {
                File.Move(tempPath, destination);
            }

            if (!File.Exists(destination))
                throw new IOException("The destination was not present after the atomic replacement.");

            var finalBytes = File.ReadAllBytes(destination);
            if (!finalBytes.AsSpan().SequenceEqual(content))
                throw new IOException("The destination did not verify with the complete generated content.");

            return new AtomicWriteResult(
                destination,
                ComputeOutputFingerprint(finalBytes),
                true);
        }
        catch
        {
            if (File.Exists(tempPath) &&
                IsOwnedTemporaryFile(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // The app-owned temp remains identifiable for interrupted-run cleanup.
                }
            }

            throw;
        }
    }

    public IReadOnlyList<string> CleanUpOwnedTemporaryFiles()
    {
        var removed = new List<string>();
        if (!Directory.Exists(_pathSafety.OutputRoot))
            return removed;

        foreach (var tempPath in Directory.EnumerateFiles(
            _pathSafety.OutputRoot,
            "*" + TemporaryFileSuffix,
            SearchOption.AllDirectories))
        {
            if (!IsOwnedTemporaryFile(tempPath))
                continue;

            try
            {
                var safeTempPath = _pathSafety.ValidateWriteDestination(tempPath);
                File.Delete(safeTempPath);
                removed.Add(safeTempPath);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or PathSafetyException)
            {
                // Leave files that cannot be proven safe or deleted; never treat them as output.
            }
        }

        return removed.AsReadOnly();
    }

    public static bool IsOwnedTemporaryFile(string path)
    {
        var fileName = Path.GetFileName(path);
        if (!fileName.StartsWith(TemporaryFilePrefix, StringComparison.Ordinal) ||
            !fileName.EndsWith(TemporaryFileSuffix, StringComparison.Ordinal))
            return false;

        var identity = fileName
            .Substring(TemporaryFilePrefix.Length, fileName.Length - TemporaryFilePrefix.Length - TemporaryFileSuffix.Length);
        return identity.Length == 32 &&
               identity.All(character => char.IsAsciiHexDigit(character));
    }

    private static string ComputeOutputFingerprint(byte[] bytes)
    {
        var text = Encoding.UTF8.GetString(bytes);
        if (text.StartsWith("---", StringComparison.Ordinal))
        {
            var firstLineEnd = text.IndexOf('\n');
            var closingStart = firstLineEnd >= 0
                ? text.IndexOf("\n---", firstLineEnd + 1, StringComparison.Ordinal)
                : -1;
            if (closingStart >= 0)
            {
                var bodyStart = closingStart + 4;
                if (bodyStart < text.Length && text[bodyStart] == '\r')
                    bodyStart++;
                if (bodyStart < text.Length && text[bodyStart] == '\n')
                    bodyStart++;
                text = bodyStart < text.Length ? text[bodyStart..] : string.Empty;
            }
        }

        return FingerprintHelper.ComputeFullFingerprint(text);
    }
}
