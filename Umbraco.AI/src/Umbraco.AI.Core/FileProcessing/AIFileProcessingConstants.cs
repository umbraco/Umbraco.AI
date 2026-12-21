namespace Umbraco.AI.Core.FileProcessing;

/// <summary>
/// Shared limits for file-processing handlers that extract text from uploaded files.
/// </summary>
internal static class AIFileProcessingConstants
{
    /// <summary>
    /// The maximum number of characters of a file's text sent to the model in a chat attachment,
    /// to keep a single attached file from consuming excessive context budget. Applied by
    /// <see cref="AIFileProcessingChatClient"/>; handlers return the full text.
    /// </summary>
    public const int MaxExtractedCharacters = 100_000;

    /// <summary>
    /// The note appended to a chat attachment's text when it is cut at <see cref="MaxExtractedCharacters"/>.
    /// </summary>
    public const string TruncationNote = "\n\n[Content truncated due to size limits]";

    /// <summary>
    /// The MIME type of a PDF document.
    /// </summary>
    public const string PdfMimeType = "application/pdf";

    /// <summary>
    /// The heading text that labels a file's extracted text wherever it is shown to a model.
    /// </summary>
    public const string FileContentLabel = "File content";
}
