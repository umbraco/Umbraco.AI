namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// What a list of conversations is sorted by.
/// </summary>
public enum AIConversationOrderBy
{
    /// <summary>The newest message, or the created date for a conversation with none.</summary>
    LastActivity = 0,

    /// <summary>The title, ignoring case. Untitled conversations sort before titled ones.</summary>
    Name = 1,

    /// <summary>The created date.</summary>
    Created = 2,
}
