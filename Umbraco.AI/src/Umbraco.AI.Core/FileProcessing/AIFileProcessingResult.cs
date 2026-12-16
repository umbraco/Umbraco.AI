namespace Umbraco.AI.Core.FileProcessing;

/// <summary>
/// The result of processing a file for text extraction.
/// </summary>
/// <param name="Content">The extracted text content.</param>
/// <param name="WasTruncated">Whether the content was truncated due to size limits.</param>
public record AIFileProcessingResult(string Content, bool WasTruncated)
{
    /// <summary>
    /// The number of pages in the source file, when the format has pages (e.g. PDF); otherwise <c>null</c>.
    /// </summary>
    public int? PageCount { get; init; }
}
