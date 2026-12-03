using Umbraco.AI.Core.UserData;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Core.PersonalContext;

/// <summary>
/// Deletes a user's personal context when an admin erases their AI data, the same way
/// <see cref="UserDeletedPersonalContextHandler"/> does when the user is deleted.
/// </summary>
internal sealed class UserDataErasingPersonalContextHandler : INotificationAsyncHandler<AIUserDataErasingNotification>
{
    private readonly IAIPersonalContextService _service;

    /// <summary>
    /// Initializes a new instance of the <see cref="UserDataErasingPersonalContextHandler"/> class.
    /// </summary>
    public UserDataErasingPersonalContextHandler(IAIPersonalContextService service)
        => _service = service;

    /// <inheritdoc />
    public Task HandleAsync(AIUserDataErasingNotification notification, CancellationToken cancellationToken)
        => _service.DeletePersonalContextAsync(notification.UserKey, cancellationToken);
}
