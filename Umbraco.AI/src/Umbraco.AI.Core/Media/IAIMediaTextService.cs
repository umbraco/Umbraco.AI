namespace Umbraco.AI.Core.Media;

/// <summary>
/// Reads the text of a media item's file, keeping the result until the file changes.
/// </summary>
public interface IAIMediaTextService
{
    /// <summary>
    /// Gets the text of a media item's file. Reads the file only when no stored text matches it.
    /// </summary>
    /// <param name="mediaKey">The key of the media item.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The text and the status of the read. Never <c>null</c>.</returns>
    Task<AIMediaText> GetMediaTextAsync(Guid mediaKey, CancellationToken cancellationToken = default);
}
