using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Deletes a user's own memory layers ("about you" and "you + this agent") when the user is deleted.
/// Memories they saved into shared spaces, such as a project, stay.
/// </summary>
internal sealed class UserDeletedMemoryHandler : INotificationAsyncHandler<UserDeletedNotification>
{
    private readonly IAIMemoryService _service;

    /// <summary>
    /// Initializes a new instance of the <see cref="UserDeletedMemoryHandler"/> class.
    /// </summary>
    public UserDeletedMemoryHandler(IAIMemoryService service)
        => _service = service;

    /// <inheritdoc />
    public async Task HandleAsync(UserDeletedNotification notification, CancellationToken cancellationToken)
    {
        foreach (var user in notification.DeletedEntities)
        {
            await _service.DeleteMemoriesByUserAsync(user.Key, cancellationToken);
        }
    }
}
