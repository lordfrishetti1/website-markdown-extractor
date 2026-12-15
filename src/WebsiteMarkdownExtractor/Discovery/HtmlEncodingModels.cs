using AngleSharp.Dom;

namespace WebsiteMarkdownExtractor.Discovery;

public enum HtmlEncodingSource
{
    ByteOrderMark,
    MetaCharset,
    HttpEquivMeta,
    ParserDetected,
    WebsiteFallback,
    GlobalFallback
}

public sealed record HtmlEncodingEvidence(
    string EncodingName,
    HtmlEncodingSource Source,
    bool UsedFallback,
    string? DeclaredEncoding);

public sealed record HtmlDecodingDiagnostic(
    string Message,
    bool IsError,
    bool RequiresReview);

public sealed class HtmlDocumentLoadResult
{
    public string SourceRelativePath { get; }
    public string? AbsoluteSourcePath { get; }
    public string? HtmlText { get; }
    public IDocument? Document { get; }
    public HtmlEncodingEvidence? EncodingEvidence { get; }
    public int ReplacementCharacterCount { get; }
    public IReadOnlyList<HtmlDecodingDiagnostic> Diagnostics { get; }
    public bool RequiresReview => Diagnostics.Any(diagnostic => diagnostic.RequiresReview);
    public bool IsSuccessful => Document is not null && Diagnostics.All(diagnostic => !diagnostic.IsError);

    internal HtmlDocumentLoadResult(
        string sourceRelativePath,
        string? htmlText,
        IDocument? document,
        HtmlEncodingEvidence? encodingEvidence,
        int replacementCharacterCount,
        IReadOnlyList<HtmlDecodingDiagnostic> diagnostics,
        string? absoluteSourcePath = null)
    {
        SourceRelativePath = sourceRelativePath;
        AbsoluteSourcePath = absoluteSourcePath;
        HtmlText = htmlText;
        Document = document;
        EncodingEvidence = encodingEvidence;
        ReplacementCharacterCount = replacementCharacterCount;
        Diagnostics = diagnostics;
    }
}
