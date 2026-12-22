namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>Thrown when a conversation's owner tries to leave it. They hand over to someone else first.</summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, so catch it before the catch that answers 404.</remarks>
internal sealed class AIConversationOwnerCannotLeaveException : InvalidOperationException
{
    public AIConversationOwnerCannotLeaveException(Guid conversationId)
        : base($"The owner of conversation '{conversationId}' can't leave it without handing it over.")
    {
    }
}
