using Umbraco.AI.Core.UserData;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Deletes a user's own memory layers ("about you" and "you + this agent") when an admin erases their
/// AI data, the same way <see cref="UserDeletedMemoryHandler"/> does when the user is deleted.
/// Memories they saved into shared spaces, such as a project, stay.
/// </summary>
internal sealed class UserDataErasingMemoryHandler : INotificationAsyncHandler<AIUserDataErasingNotification>
{
    private readonly IAIMemoryService _service;

    /// <summary>
    /// Initializes a new instance of the <see cref="UserDataErasingMemoryHandler"/> class.
    /// </summary>
    public UserDataErasingMemoryHandler(IAIMemoryService service)
        => _service = service;

    /// <inheritdoc />
    public async Task HandleAsync(AIUserDataErasingNotification notification, CancellationToken cancellationToken)
        => await _service.DeleteMemoriesByUserAsync(notification.UserKey, cancellationToken);
}
