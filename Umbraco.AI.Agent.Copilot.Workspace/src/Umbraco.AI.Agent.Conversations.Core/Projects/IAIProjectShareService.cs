using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// Sharing one of the acting user's own projects with other backoffice users, and leaving a project shared
/// with them. A share covers every conversation in the project. Owner-side methods treat not-found and
/// not-owned alike, so ownership can't be probed.
/// </summary>
public interface IAIProjectShareService
{
    /// <summary>
    /// Creates or updates an active share for each of <paramref name="recipientUserKeys"/> and returns the
    /// project's active shares. A recipient who already has one has its scope mode changed in place.
    /// </summary>
    /// <param name="projectId">The project.</param>
    /// <param name="recipientUserKeys">The backoffice users to share with.</param>
    /// <param name="scopeMode">
    /// <see cref="AIConversationShareScopeMode.Live"/> (read only) or
    /// <see cref="AIConversationShareScopeMode.Collaborative"/>. Snapshot is refused.
    /// </param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<IReadOnlyList<AIProjectShare>> ShareProjectAsync(
        Guid projectId,
        IReadOnlyList<Guid> recipientUserKeys,
        AIConversationShareScopeMode scopeMode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the active (non-revoked) shares of a project the acting user owns or collaborates on. Throws for
    /// anyone else, a read-only recipient included.
    /// </summary>
    Task<IReadOnlyList<AIProjectShare>> GetProjectSharesAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes one recipient's active share of one of the acting user's own projects. Throws if they have
    /// none.
    /// </summary>
    Task RevokeProjectShareAsync(
        Guid projectId,
        Guid recipientUserKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the acting user from a project shared with them. The owner can't leave: they use
    /// <see cref="TransferProjectOwnerAsync"/>. Throws if the acting user has no active share. Conversations
    /// the user started in the project stay theirs.
    /// </summary>
    Task LeaveProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes every share of one of the acting user's own projects. The owner stays. Does nothing when there
    /// is nothing to revoke.
    /// </summary>
    Task StopSharingProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes an active collaborator the owner of one of the acting user's own projects and returns it. The old
    /// owner stays as a collaborator, or leaves when <paramref name="leave"/> is true. Attachments with no
    /// recorded user stay attributed to the old owner. Conversations in the project keep their own owners.
    /// </summary>
    Task<AIProject> TransferProjectOwnerAsync(
        Guid projectId,
        Guid newOwnerUserKey,
        bool leave,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a paged list of the projects shared with the acting user, to collaborate or to read, newest share
    /// first. Their own projects are not listed.
    /// </summary>
    Task<(IReadOnlyList<AISharedProjectSummary> Items, int Total)> GetSharedProjectsPagedAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default);
}
