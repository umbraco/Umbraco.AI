using System.Runtime.InteropServices;
using System.Text;

using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Outline;

namespace Umbraco.AI.Core.FileProcessing;

/// <summary>
/// Extracts text content from PDF documents, keeping page boundaries as <c>--- Page N ---</c> lines
/// and writing each bookmark as a Markdown heading at the start of its page.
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

        var headings = ReadBookmarkHeadings(document);
        var sb = new StringBuilder();
        var pageCount = 0;

        foreach (var page in document.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (pageCount > 0)
            {
                sb.Append("\n--- Page ").Append(page.Number).Append(" ---\n");
            }

            if (headings.TryGetValue(page.Number, out var pageHeadings))
            {
                foreach (var heading in pageHeadings)
                {
                    sb.Append(heading).Append('\n');
                }
            }

            sb.Append(ContentOrderTextExtractor.GetText(page).Trim());
            pageCount++;
        }

        return Task.FromResult(new AIFileProcessingResult(sb.ToString(), WasTruncated: false)
        {
            PageCount = pageCount,
        });
    }

    /// <summary>Reads the usable bookmarks as Markdown heading lines, grouped by page in outline order.</summary>
    private static Dictionary<int, List<string>> ReadBookmarkHeadings(PdfDocument document)
    {
        var headings = new Dictionary<int, List<string>>();

        try
        {
            if (document.TryGetBookmarks(out var bookmarks))
            {
                Collect(bookmarks.Roots, 1, document.NumberOfPages, headings);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A broken outline must not stop the page text from being read: fall back to no headings.
            headings.Clear();
        }

        return headings;
    }

    private static void Collect(
        IReadOnlyList<BookmarkNode> nodes,
        int level,
        int pageCount,
        Dictionary<int, List<string>> headings)
    {
        foreach (var node in nodes)
        {
            if (node is DocumentBookmarkNode documentNode
                && documentNode.PageNumber >= 1
                && documentNode.PageNumber <= pageCount)
            {
                var title = string.Join(' ', node.Title.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
                if (title.Length > 0)
                {
                    if (!headings.TryGetValue(documentNode.PageNumber, out var list))
                    {
                        headings[documentNode.PageNumber] = list = [];
                    }

                    list.Add(new string('#', Math.Min(level, 6)) + " " + title);
                }
            }

            Collect(node.Children, level + 1, pageCount, headings);
        }
    }
}
