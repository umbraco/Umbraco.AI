using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Core.PersonalContext;

/// <summary>
/// Deletes a user's personal context when the user is deleted, so no personal data outlives them.
/// </summary>
internal sealed class UserDeletedPersonalContextHandler : INotificationAsyncHandler<UserDeletedNotification>
{
    private readonly IAIPersonalContextService _service;

    /// <summary>
    /// Initializes a new instance of the <see cref="UserDeletedPersonalContextHandler"/> class.
    /// </summary>
    public UserDeletedPersonalContextHandler(IAIPersonalContextService service)
        => _service = service;

    /// <inheritdoc />
    public async Task HandleAsync(UserDeletedNotification notification, CancellationToken cancellationToken)
    {
        foreach (var user in notification.DeletedEntities)
        {
            await _service.DeletePersonalContextAsync(user.Key, cancellationToken);
        }
    }
}
