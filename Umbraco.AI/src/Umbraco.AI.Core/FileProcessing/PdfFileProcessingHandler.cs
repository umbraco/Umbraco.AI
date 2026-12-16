using System.Runtime.InteropServices;
using System.Text;

using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Umbraco.AI.Core.FileProcessing;

/// <summary>
/// Extracts text content from PDF documents, keeping page boundaries as <c>--- Page N ---</c> lines.
/// Damaged or encrypted PDFs throw from <see cref="ProcessAsync"/>; callers handle it.
/// </summary>
internal sealed class PdfFileProcessingHandler : IAIFileProcessingHandler
{
    private const string PdfMimeType = "application/pdf";

    /// <inheritdoc />
    public Task<bool> CanHandleAsync(string mimeType, CancellationToken cancellationToken = default)
        => Task.FromResult(string.Equals(mimeType, PdfMimeType, StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc />
    public Task<AIFileProcessingResult> ProcessAsync(
        ReadOnlyMemory<byte> data,
        string mimeType,
        string? filename,
        CancellationToken cancellationToken = default)
    {
        using var stream = MemoryMarshal.TryGetArray(data, out var segment)
            ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, writable: false)
            : new MemoryStream(data.ToArray());

        using var document = PdfDocument.Open(stream);

        var sb = new StringBuilder();
        var pageCount = 0;

        foreach (var page in document.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (pageCount > 0)
            {
                sb.Append("\n--- Page ").Append(page.Number).Append(" ---\n");
            }

            sb.Append(ContentOrderTextExtractor.GetText(page).Trim());
            pageCount++;
        }

        return Task.FromResult(new AIFileProcessingResult(sb.ToString(), WasTruncated: false)
        {
            PageCount = pageCount,
        });
    }
}
