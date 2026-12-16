using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Core.Media;

/// <summary>
/// Removes the stored file text of deleted media items, so no row outlives its media item.
/// </summary>
internal sealed class AIMediaTextDeletedHandler : INotificationAsyncHandler<MediaDeletedNotification>
{
    private readonly IAIMediaTextRepository _repository;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIMediaTextDeletedHandler"/> class.
    /// </summary>
    public AIMediaTextDeletedHandler(IAIMediaTextRepository repository)
        => _repository = repository;

    /// <inheritdoc />
    public Task HandleAsync(MediaDeletedNotification notification, CancellationToken cancellationToken)
        => _repository.DeleteByMediaKeysAsync(notification.DeletedEntities.Select(m => m.Key), cancellationToken);
}
