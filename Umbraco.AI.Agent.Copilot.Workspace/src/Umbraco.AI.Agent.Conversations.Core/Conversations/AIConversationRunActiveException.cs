namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Thrown when a change to a conversation's messages is refused because a reply is running.
/// </summary>
internal sealed class AIConversationRunActiveException : InvalidOperationException
{
    public AIConversationRunActiveException(Guid conversationId)
        : base($"A reply is running in conversation '{conversationId}'.")
    {
    }
}
