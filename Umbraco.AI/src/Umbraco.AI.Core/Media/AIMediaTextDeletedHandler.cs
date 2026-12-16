using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Core.Media;

/// <summary>
/// Removes the stored file text of deleted media items, so no row outlives its media item.
/// </summary>
internal sealed class AIMediaTextDeletedHandler : INotificationAsyncHandler<MediaDeletedNotification>
{
    private readonly IAIMediaTextCleanup _cleanup;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIMediaTextDeletedHandler"/> class.
    /// </summary>
    public AIMediaTextDeletedHandler(IAIMediaTextCleanup cleanup)
        => _cleanup = cleanup;

    /// <inheritdoc />
    public Task HandleAsync(MediaDeletedNotification notification, CancellationToken cancellationToken)
        => _cleanup.DeleteMediaTextAsync(notification.DeletedEntities.Select(m => m.Key), cancellationToken);
}
