using Umbraco.AI.Core.UserData;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Removes a user's pins and own archives when an admin erases their AI data.
/// </summary>
internal sealed class AIUserDataErasingConversationStateHandler : INotificationAsyncHandler<AIUserDataErasingNotification>
{
    private readonly IAIConversationRepository _repository;

    public AIUserDataErasingConversationStateHandler(IAIConversationRepository repository)
        => _repository = repository;

    public async Task HandleAsync(AIUserDataErasingNotification notification, CancellationToken cancellationToken)
        => await _repository.DeleteUserStatesAsync(notification.UserKey, cancellationToken);
}
