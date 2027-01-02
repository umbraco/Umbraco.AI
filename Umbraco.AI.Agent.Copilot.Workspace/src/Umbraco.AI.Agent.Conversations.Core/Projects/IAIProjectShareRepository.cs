using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// Repository for project share persistence. Internal implementation detail: external callers go
/// through the service layer.
/// </summary>
/// <remarks>
/// Every write that changes who can take part in a project writes the project row first, in the same
/// transaction, and checks the owner there. So shares, leaving, stopping and handing over run one at a time
/// per project, and can't act on an owner that has since changed.
/// </remarks>
internal interface IAIProjectShareRepository
{
    /// <summary>
    /// Gets the active (non-revoked) share of a project addressed to one user, or <c>null</c> if none
    /// exists.
    /// </summary>
    Task<AIProjectShare?> GetActiveShareAsync(
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the recipient's active share, or inserts one (<c>WasCreated: true</c>). Returns <c>null</c>,
    /// writing nothing, when <see cref="AIProjectShare.SharedByUserKey"/> doesn't own the project or the
    /// recipient does.
    /// </summary>
    Task<(AIProjectShare Share, bool WasCreated)?> SaveAsync(
        AIProjectShare share,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a page of the projects someone else owns that an active Collaborative or Live share gives the user,
    /// newest share first, with a total.
    /// </summary>
    Task<(IReadOnlyList<AISharedProjectSummary> Items, int Total)> GetSharedWithUserPagedAsync(
        Guid userKey,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>Gets every active (non-revoked) share of a project.</summary>
    Task<IReadOnlyList<AIProjectShare>> GetActiveByProjectAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes a recipient's active share. <c>false</c> when there is none, or
    /// <paramref name="ownerUserKey"/> doesn't own the project.
    /// </summary>
    Task<bool> RevokeAsync(
        Guid projectId,
        Guid ownerUserKey,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>Revokes a recipient's own active share, unless they own the project.</summary>
    Task<AIConversationLeaveResult> LeaveAsync(
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes every active share of a project and returns the recipients they belonged to, or <c>null</c>
    /// when <paramref name="ownerUserKey"/> doesn't own the project.
    /// </summary>
    Task<IReadOnlyList<Guid>?> RevokeAllAsync(
        Guid projectId,
        Guid ownerUserKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Hands a project to a collaborator, in one transaction: changes its owner, revokes the new owner's
    /// share, gives the old owner a Collaborative share (unless <paramref name="leave"/>), and records the old
    /// owner as the contributor of every project attachment that has none. Conversations in the project are
    /// not touched.
    /// </summary>
    Task<AIConversationTransferResult> TransferOwnerAsync(
        Guid projectId,
        Guid currentOwnerUserKey,
        Guid newOwnerUserKey,
        bool leave,
        CancellationToken cancellationToken = default);
}
