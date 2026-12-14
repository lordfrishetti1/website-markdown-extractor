using System.Text;
using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Reporting;

public enum LogLevel
{
    Normal,
    Verbose
}

public sealed class StructuredLogger : IDisposable
{
    private readonly object _sync = new();
    private readonly AtomicOutputWriter? _outputWriter;
    private readonly string? _logDestination;
    private readonly TextWriter _console;
    private readonly StringBuilder _buffer = new();
    private readonly bool _verbose;

    public StructuredLogger(
        TextWriter? console = null,
        PathSafetyValidator? pathSafety = null,
        string? logDestination = null,
        bool verbose = false)
    {
        _console = console ?? TextWriter.Null;
        _verbose = verbose;

        if (pathSafety is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(logDestination);
            _outputWriter = new AtomicOutputWriter(pathSafety);
            _logDestination = pathSafety.ValidateWriteDestination(logDestination);
        }
    }

    public void Log(LogLevel level, string message)
    {
        if (level == LogLevel.Verbose && !_verbose)
            return;

        var line = $"[{DateTime.UtcNow:O}] {level.ToString().ToUpperInvariant()} {message}";
        lock (_sync)
        {
            _console.WriteLine(line);
            _buffer.AppendLine(line);

            if (_outputWriter is not null)
            {
                var existing = File.Exists(_logDestination!)
                    ? File.ReadAllText(_logDestination!)
                    : string.Empty;
                _outputWriter.WriteUtf8Text(_logDestination!, existing + line + Environment.NewLine);
            }
        }
    }

    public void WriteSuccess(string destination, string message)
    {
        Log(LogLevel.Normal, $"{message}: {destination}");
    }

    public void Dispose()
    {
        lock (_sync)
        {
            // No resources are owned beyond TextWriter and output files.
        }
    }
}
