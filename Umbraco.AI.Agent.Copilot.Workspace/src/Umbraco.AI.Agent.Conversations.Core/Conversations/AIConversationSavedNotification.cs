using Umbraco.AI.Core.Models.Notifications;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Published after an <see cref="AIConversation"/> has been saved (created or updated). Not cancelable.
/// </summary>
public sealed class AIConversationSavedNotification : AIEntitySavedNotification<AIConversation>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIConversationSavedNotification"/> class.
    /// </summary>
    /// <param name="entity">The conversation that was saved.</param>
    /// <param name="messages">Event messages from the save operation.</param>
    public AIConversationSavedNotification(AIConversation entity, EventMessages messages)
        : base(entity, messages)
    {
    }

    // What the save did that other people's lists show. A save that changes none of it says None.
    internal AIConversationSaveChange Change { get; init; }
}

/// <summary>What a saved conversation's lists have to show differently.</summary>
[Flags]
internal enum AIConversationSaveChange
{
    None = 0,

    /// <summary>This is the conversation's first save.</summary>
    Created = 1,

    Title = 2,

    /// <summary>Its contexts or resources changed.</summary>
    Attachments = 4,

    /// <summary>It went into, out of or between projects, which changes who can open it.</summary>
    Moved = 8,

    /// <summary>It was archived or restored for everyone.</summary>
    Archived = 16,
}
