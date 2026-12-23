namespace Umbraco.AI.Agent.Conversations.Core.Access;

/// <summary>
/// What a user can do with a conversation or a project. Ordered from least to most, so a level can be
/// compared: <c>level &gt;= AIConversationAccessLevel.Collaborator</c>.
/// </summary>
public enum AIConversationAccessLevel
{
    /// <summary>No access.</summary>
    None = 0,

    /// <summary>Read-only, through the shared view (any share that isn't Collaborative).</summary>
    Viewer = 1,

    /// <summary>Takes part: reads as a member and adds to it (a Collaborative share).</summary>
    Collaborator = 2,

    /// <summary>Owns it.</summary>
    Owner = 3,
}
