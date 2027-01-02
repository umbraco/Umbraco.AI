namespace Umbraco.AI.Agent.Conversations.Persistence.Conversations;

/// <summary>
/// One user's own pin and "archived for me" on one conversation. A user with neither has no row.
/// </summary>
internal sealed class AIConversationUserStateEntity
{
    public Guid ConversationId { get; set; }

    public Guid UserKey { get; set; }

    public bool IsPinned { get; set; }

    public bool IsArchived { get; set; }
}
