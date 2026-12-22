namespace Umbraco.AI.Agent.Conversations.Core.Access;

/// <summary>
/// Answers what a given user can do with a conversation or a project. It takes the user key explicitly
/// and never reads the signed-in user, so it can be asked outside a request. The caller decides which
/// level an operation needs.
/// </summary>
public interface IAIConversationAccessService
{
    /// <summary>
    /// Gets a user's access to a conversation: the highest of ownership, the conversation's own active
    /// share and, when it is in a project, access through that project. The starter of a conversation in a
    /// project is its owner only while they own the project or are a collaborator on it. While they are, the
    /// project's owner is a <see cref="AIConversationAccessLevel.Collaborator"/> on it; while they aren't, the
    /// project's owner is its <see cref="AIConversationAccessLevel.Owner"/>. A missing conversation gives
    /// <see cref="AIConversationAccessLevel.None"/>.
    /// </summary>
    Task<AIConversationAccessLevel> GetConversationAccessAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether a user sees a conversation as it is now: its owner or a collaborator, an active Live share on
    /// it, or any access to its project. A Snapshot share alone isn't enough, which the
    /// <see cref="AIConversationAccessLevel.Viewer"/> level can't tell apart. A missing conversation gives
    /// <c>false</c>.
    /// </summary>
    Task<bool> CanFollowConversationAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a user's access to a project: ownership or the project's own active share. A missing project
    /// gives <see cref="AIConversationAccessLevel.None"/>.
    /// </summary>
    Task<AIConversationAccessLevel> GetProjectAccessAsync(
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken = default);
}
