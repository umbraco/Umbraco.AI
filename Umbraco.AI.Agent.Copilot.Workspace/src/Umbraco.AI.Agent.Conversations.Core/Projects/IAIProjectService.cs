namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// Service for project operations. Like <see cref="Conversations.IAIConversationService"/>, every
/// operation is scoped to the acting backoffice user. Reads return the caller's own projects, and writes are
/// rejected for projects the caller does not own, except <see cref="GetProjectForReaderAsync"/> and
/// <see cref="UpdateProjectAttachmentsAsync"/>, which also allow people the project is shared with (F-SEC).
/// </summary>
public interface IAIProjectService
{
    /// <summary>Gets one of the acting user's projects (with resources and context ids) by id, or null.</summary>
    Task<AIProject?> GetProjectAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a project by id when the acting user owns it or it is shared with them, to collaborate or to
    /// read, or null otherwise. <see cref="AIProject.Access"/> says which. For reads only: a write that needs
    /// ownership uses <see cref="GetProjectAsync"/>.
    /// </summary>
    /// <remarks>
    /// A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it.
    /// </remarks>
    Task<AIProject?> GetProjectForReaderAsync(Guid id, CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(GetProjectForReaderAsync)}.");

    /// <summary>Gets a paged list of the acting user's projects, newest first.</summary>
    Task<(IReadOnlyList<AIProject> Items, int Total)> GetProjectsPagedAsync(
        int skip,
        int take,
        string? search = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or updates a project owned by the acting user. Throws when it adds or repoints an attachment
    /// the acting user can't use.
    /// </summary>
    Task<AIProject> SaveProjectAsync(AIProject project, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces a project's contexts and resources, for its owner or a collaborator, and returns it. Nothing
    /// else changes. A collaborator can remove or change only what they added. Nobody, the owner included,
    /// can add or repoint an attachment to something they can't use; that throws.
    /// </summary>
    /// <remarks>
    /// A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it.
    /// </remarks>
    Task<AIProject> UpdateProjectAttachmentsAsync(
        Guid id,
        IReadOnlyList<Guid> contextIds,
        IReadOnlyList<AIAttachedResource> resources,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(UpdateProjectAttachmentsAsync)}.");

    /// <summary>
    /// Deletes one of the acting user's projects. Its directly-attached resources cascade-delete. The
    /// delete is blocked if the project still holds any conversation, including ones other members started —
    /// they must be moved to another project or deleted first.
    /// </summary>
    Task DeleteProjectAsync(Guid id, CancellationToken cancellationToken = default);
}
