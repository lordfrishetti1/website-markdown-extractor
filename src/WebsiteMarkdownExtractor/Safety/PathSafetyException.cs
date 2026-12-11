namespace WebsiteMarkdownExtractor.Safety;

public sealed class PathSafetyException : IOException
{
    public PathSafetyException(string message) : base(message)
    {
    }

    public PathSafetyException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
