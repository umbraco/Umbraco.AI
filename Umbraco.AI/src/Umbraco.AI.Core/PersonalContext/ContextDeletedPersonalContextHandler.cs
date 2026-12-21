using Umbraco.AI.Core.Contexts;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Core.PersonalContext;

/// <summary>
/// Drops a deleted AI Context from every user's picked list, so no list points at nothing.
/// </summary>
internal sealed class ContextDeletedPersonalContextHandler : INotificationAsyncHandler<AIContextDeletedNotification>
{
    private readonly IAIPersonalContextService _service;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContextDeletedPersonalContextHandler"/> class.
    /// </summary>
    public ContextDeletedPersonalContextHandler(IAIPersonalContextService service)
        => _service = service;

    /// <inheritdoc />
    public Task HandleAsync(AIContextDeletedNotification notification, CancellationToken cancellationToken)
        => _service.RemoveContextFromPersonalContextsAsync(notification.EntityId, cancellationToken);
}
