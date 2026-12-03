using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Core.UserData;

/// <summary>
/// Erases a user's AI data by publishing <see cref="AIUserDataErasingNotification"/>; core has no idea what
/// other packages store, so each one deletes its own data in a handler.
/// </summary>
/// <remarks>
/// The notification is published with <see cref="CancellationToken.None"/> so a client disconnect can't leave an erase half done.
/// </remarks>
internal sealed class AIUserDataEraseService : IAIUserDataEraseService
{
    private readonly IEventAggregator _eventAggregator;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIUserDataEraseService"/> class.
    /// </summary>
    public AIUserDataEraseService(IEventAggregator eventAggregator)
        => _eventAggregator = eventAggregator;

    /// <inheritdoc />
    public async Task EraseUserDataAsync(Guid userKey, CancellationToken cancellationToken = default)
    {
        var notification = new AIUserDataErasingNotification(userKey, new EventMessages());
        await _eventAggregator.PublishAsync(notification, CancellationToken.None);
    }
}
