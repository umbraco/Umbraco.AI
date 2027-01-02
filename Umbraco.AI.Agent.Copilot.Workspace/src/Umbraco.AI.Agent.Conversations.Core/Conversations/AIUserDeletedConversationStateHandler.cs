using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Removes a user's pins and own archives when the user is deleted, and cancels the approval requests only
/// they could answer.
/// </summary>
internal sealed class AIUserDeletedConversationStateHandler : INotificationAsyncHandler<UserDeletedNotification>
{
    private readonly IAIConversationRepository _repository;

    public AIUserDeletedConversationStateHandler(IAIConversationRepository repository)
        => _repository = repository;

    public async Task HandleAsync(UserDeletedNotification notification, CancellationToken cancellationToken)
    {
        foreach (var user in notification.DeletedEntities)
        {
            await _repository.DeleteUserStatesAsync(user.Key, cancellationToken);
            await _repository.CloseApprovalRequestsOfUserAsync(user.Key, cancellationToken);
        }
    }
}
