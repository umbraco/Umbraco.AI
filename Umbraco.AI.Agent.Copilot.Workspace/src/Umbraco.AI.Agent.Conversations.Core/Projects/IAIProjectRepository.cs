namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// Repository for project persistence (project + its directly-attached resources). Internal
/// implementation detail — external callers go through the service layer.
/// </summary>
internal interface IAIProjectRepository
{
    /// <summary>Gets a project (with its resources and context ids) by id, or null.</summary>
    Task<AIProject?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Gets a paged list of a user's projects, newest first, optionally filtered by name.</summary>
    Task<(IReadOnlyList<AIProject> Items, int Total)> GetPagedAsync(
        Guid userKey,
        int skip,
        int take,
        string? search = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or updates a project. On update, reconciles the resource collection (adds new, updates
    /// existing, removes deleted) and bumps <see cref="AIProject.Version"/>.
    /// </summary>
    /// <remarks>
    /// <paramref name="reconcile"/> is given the stored project (null on create) inside the write scope and
    /// may change <paramref name="project"/> or throw.
    /// </remarks>
    Task<AIProject> SaveAsync(
        AIProject project,
        Action<AIProject?> reconcile,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates only a project's contexts and resources. <paramref name="apply"/> is given the stored project
    /// inside the write scope; only the context ids, their contributors and the resources it leaves on it are
    /// saved. Returns it, or null if it no longer exists.
    /// </summary>
    Task<AIProject?> UpdateAttachmentsAsync(
        Guid id,
        Action<AIProject> apply,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a project. Its directly-attached resources cascade-delete. Callers block deletion of a
    /// project that still owns conversations at the service layer; the conversation FK's
    /// <c>SetNull</c> behaviour remains only as a DB-level backstop.
    /// </summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
