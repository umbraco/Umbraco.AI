using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Published after who has access to an <see cref="AIConversation"/> has changed: a share was revoked or its
/// access changed, a recipient left, sharing was stopped or the owner changed. Not cancelable, and
/// published after the change is committed (inside an outer
/// scope of the caller's, once that scope completes). A new share publishes
/// <see cref="AIConversationShareCreatedNotification"/> instead.
/// </summary>
public sealed class AIConversationMembersChangedNotification : StatefulNotification
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIConversationMembersChangedNotification"/> class.
    /// </summary>
    /// <param name="conversationId">The conversation whose members changed.</param>
    /// <param name="removedUserKeys">The users who can no longer open the conversation.</param>
    /// <param name="messages">Event messages from the operation.</param>
    public AIConversationMembersChangedNotification(
        Guid conversationId,
        IReadOnlyList<Guid> removedUserKeys,
        EventMessages messages)
    {
        ConversationId = conversationId;
        RemovedUserKeys = removedUserKeys;
        Messages = messages;
    }

    /// <summary>Gets the conversation whose members changed.</summary>
    public Guid ConversationId { get; }

    /// <summary>
    /// Gets the users who have lost all access to the conversation. Empty when nobody did, for example when
    /// the owner handed over and stayed. A user who can still open it through its project is not listed.
    /// </summary>
    public IReadOnlyList<Guid> RemovedUserKeys { get; }

    // Whose active share was saved again, possibly with less access. They still have some.
    internal IReadOnlyList<Guid> ChangedUserKeys { get; init; } = [];

    /// <summary>Gets the event messages.</summary>
    public EventMessages Messages { get; }
}
