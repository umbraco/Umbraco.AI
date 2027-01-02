namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Thrown when someone who can read a conversation, but doesn't have the owner's controls on it, archives or
/// restores it for everyone.
/// </summary>
internal sealed class AIConversationArchiveForbiddenException : InvalidOperationException
{
    public AIConversationArchiveForbiddenException(Guid conversationId)
        : base($"Only the owner of conversation '{conversationId}' can archive or restore it for everyone.")
    {
    }
}
