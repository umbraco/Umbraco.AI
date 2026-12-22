namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>Thrown when the user chosen as a conversation's new owner isn't an active collaborator on it.</summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, so catch it before the catch that answers 404.</remarks>
internal sealed class AIConversationNewOwnerInvalidException : InvalidOperationException
{
    public AIConversationNewOwnerInvalidException(Guid conversationId, Guid userKey)
        : base($"User '{userKey}' is not a collaborator on conversation '{conversationId}'.")
    {
    }
}
