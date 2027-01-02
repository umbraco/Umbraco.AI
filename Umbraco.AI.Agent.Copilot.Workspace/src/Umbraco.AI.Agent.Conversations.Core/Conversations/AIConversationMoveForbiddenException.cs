namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Thrown when someone who has the owner's controls on a conversation, but didn't start it, changes its
/// project.
/// </summary>
internal sealed class AIConversationMoveForbiddenException : InvalidOperationException
{
    public AIConversationMoveForbiddenException(Guid conversationId)
        : base($"Only the starter of conversation '{conversationId}' can move it out of its project.")
    {
    }
}
