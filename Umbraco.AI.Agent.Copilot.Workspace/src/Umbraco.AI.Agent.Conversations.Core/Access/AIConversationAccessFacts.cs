namespace Umbraco.AI.Agent.Conversations.Core.Access;

/// <summary>
/// What decides one user's access to one conversation, read in a single query. The rules match
/// <see cref="AIConversationAccessService"/> and are shared with the conversation list.
/// </summary>
/// <param name="OwnsProject">The user owns the conversation's project.</param>
/// <param name="CollaboratesOnProject">The user has an active Collaborative share on the project.</param>
/// <param name="StarterInProject">The conversation's starter owns or collaborates on the project.</param>
/// <param name="CollaboratesOnChat">The user has an active Collaborative share on the conversation.</param>
internal sealed record AIConversationAccessFacts(
    bool OwnsProject,
    bool CollaboratesOnProject,
    bool StarterInProject,
    bool CollaboratesOnChat)
{
    /// <summary>
    /// Whether the user has the owner's controls: the starter does, unless the conversation is in a project
    /// they no longer take part in; then the project's owner does.
    /// </summary>
    public bool IsOwner(Guid? projectId, Guid starterUserKey, Guid userKey)
        => projectId is null
            ? userKey == starterUserKey
            : userKey == starterUserKey
                ? OwnsProject || CollaboratesOnProject
                : OwnsProject && !StarterInProject;

    /// <summary>Whether a user who is not the owner can take part in the conversation.</summary>
    public bool IsCollaborator => OwnsProject || CollaboratesOnProject || CollaboratesOnChat;
}
