using Umbraco.AI.Core.FileProcessing;

namespace Umbraco.AI.Extensions;

internal static class AIFileProcessingHandlerCollectionExtensions
{
    /// <summary>
    /// Returns the first handler, in collection order, that can handle <paramref name="mimeType"/>, or null.
    /// </summary>
    internal static async Task<IAIFileProcessingHandler?> FindHandlerAsync(
        this AIFileProcessingHandlerCollection handlers,
        string mimeType,
        CancellationToken cancellationToken)
    {
        foreach (var handler in handlers)
        {
            if (await handler.CanHandleAsync(mimeType, cancellationToken).ConfigureAwait(false))
            {
                return handler;
            }
        }

        return null;
    }
}
