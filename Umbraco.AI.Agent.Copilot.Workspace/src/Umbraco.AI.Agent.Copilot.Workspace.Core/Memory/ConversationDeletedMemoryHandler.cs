using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;

/// <summary>
/// Deletes a shared chat's own memories when the conversation is deleted.
/// </summary>
internal sealed class ConversationDeletedMemoryHandler : INotificationAsyncHandler<AIConversationDeletedNotification>
{
    private readonly IAIMemoryService _service;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConversationDeletedMemoryHandler"/> class.
    /// </summary>
    public ConversationDeletedMemoryHandler(IAIMemoryService service)
        => _service = service;

    /// <inheritdoc />
    public async Task HandleAsync(AIConversationDeletedNotification notification, CancellationToken cancellationToken)
        => await _service.DeleteMemoriesBySpaceAsync(
            new AIMemorySpace(WorkspaceMemorySpaceTypes.Conversation, notification.EntityId),
            cancellationToken);
}
