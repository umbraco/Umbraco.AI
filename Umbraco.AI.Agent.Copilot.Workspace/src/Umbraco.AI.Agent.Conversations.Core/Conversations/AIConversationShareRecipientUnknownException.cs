namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>Thrown when a conversation or a project is shared with a user key that isn't a backoffice user.</summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, so catch it before the catch that answers 404.</remarks>
internal sealed class AIConversationShareRecipientUnknownException : InvalidOperationException
{
    public AIConversationShareRecipientUnknownException(Guid userKey)
        : base($"'{userKey}' is not a backoffice user.")
    {
    }
}
