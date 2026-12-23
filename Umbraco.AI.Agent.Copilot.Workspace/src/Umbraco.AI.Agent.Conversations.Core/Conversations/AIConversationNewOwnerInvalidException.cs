namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>Thrown when the user chosen as a conversation's new owner isn't an active collaborator on it who can use the backoffice.</summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, so catch it before the catch that answers 404.</remarks>
internal sealed class AIConversationNewOwnerInvalidException : InvalidOperationException
{
    public AIConversationNewOwnerInvalidException(Guid conversationId, Guid userKey)
        : base($"User '{userKey}' can't be made the owner: they must be a collaborator who can use the backoffice, on conversation '{conversationId}'.")
    {
    }
}
