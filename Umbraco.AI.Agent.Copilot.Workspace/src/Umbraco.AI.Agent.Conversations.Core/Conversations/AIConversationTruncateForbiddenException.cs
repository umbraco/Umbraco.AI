namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Thrown when a collaborator regenerates a turn someone else sent.
/// </summary>
internal sealed class AIConversationTruncateForbiddenException : InvalidOperationException
{
    public AIConversationTruncateForbiddenException(Guid conversationId)
        : base($"Only the owner or the sender of the last message can regenerate in conversation '{conversationId}'.")
    {
    }
}
