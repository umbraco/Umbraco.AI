namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// Repository for project share persistence. Internal implementation detail: external callers go
/// through the service layer.
/// </summary>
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
}
