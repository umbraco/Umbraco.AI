using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;

namespace Umbraco.AI.Agent.Conversations.Extensions;

/// <summary>
/// Who owns or takes part in a conversation, and the row locks that keep the answer true until a write that
/// depends on it commits.
/// </summary>
internal static class DbContextMembershipExtensions
{
    /// <summary>
    /// Writes the conversation row without changing it, so the row is held until the transaction ends and no
    /// other change to its owner, members or attachments can land in between. SQL Server needs it:
    /// <see cref="DbContextWriteFirstExtensions.BeginWriteAsync{TEntity}"/> only locks on SQLite.
    /// </summary>
    internal static Task LockConversationAsync(
        this UmbracoAIConversationsDbContext db,
        Guid conversationId,
        CancellationToken cancellationToken)
        => db.Conversations
            .Where(e => e.Id == conversationId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Version, e => e.Version), cancellationToken);

    /// <summary>
    /// The project row's counterpart of <see cref="LockConversationAsync"/>. Every change to a project's
    /// owner, members or attachments, its deletion, and every conversation put into it takes this lock. Where
    /// both rows are needed, lock the conversation first.
    /// </summary>
    internal static Task LockProjectAsync(
        this UmbracoAIConversationsDbContext db,
        Guid projectId,
        CancellationToken cancellationToken)
        => db.Projects
            .Where(e => e.Id == projectId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Version, e => e.Version), cancellationToken);

    /// <summary>
    /// Whether the user has the owner's controls on a conversation. Its starter does, unless it is in a
    /// project they neither own nor are an active collaborator on; then the project's owner has them. Read
    /// inside the caller's transaction: lock the conversation first, and this locks its project.
    /// </summary>
    internal static async Task<bool> IsConversationOwnerAsync(
        this UmbracoAIConversationsDbContext db,
        Guid? projectId,
        Guid starterUserKey,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        if (projectId is not { } id)
        {
            return userKey == starterUserKey;
        }

        await db.LockProjectAsync(id, cancellationToken);
        return await db.IsProjectConversationOwnerAsync(id, starterUserKey, userKey, cancellationToken);
    }

    /// <summary>
    /// The rule behind <see cref="IsConversationOwnerAsync"/> for a conversation in a project, without the
    /// lock: for reads. A write uses <see cref="IsConversationOwnerAsync"/>.
    /// </summary>
    internal static async Task<bool> IsProjectConversationOwnerAsync(
        this UmbracoAIConversationsDbContext db,
        Guid projectId,
        Guid starterUserKey,
        Guid userKey,
        CancellationToken cancellationToken)
        => userKey == starterUserKey
            ? await db.HasProjectCollaboratorAsync(projectId, userKey, cancellationToken)
            : await db.Projects.AnyAsync(p => p.Id == projectId && p.UserKey == userKey, cancellationToken)
              && !await db.HasProjectCollaboratorAsync(projectId, starterUserKey, cancellationToken);

    /// <summary>
    /// The conversations in a user's own list: theirs outside a project, plus every conversation in the
    /// projects they own or are shared on, to collaborate or to read. So one they started in a project they've
    /// left isn't listed. Direct conversation shares are listed under "shared with me" instead. With a
    /// <paramref name="projectId"/>, only that project's, which is none when the user takes no part in it.
    /// </summary>
    internal static IQueryable<AIConversationEntity> ListedConversations(
        this UmbracoAIConversationsDbContext db,
        Guid userKey,
        Guid? projectId = null)
    {
        IQueryable<Guid?> projectIds = db.Projects
            .Where(p => p.UserKey == userKey)
            .Select(p => (Guid?)p.Id)
            .Concat(db.ProjectShares
                .Where(s => s.SharedWithUserKey == userKey &&
                            s.DateRevoked == null &&
                            (s.ScopeMode == (int)AIConversationShareScopeMode.Collaborative ||
                             s.ScopeMode == (int)AIConversationShareScopeMode.Live))
                .Select(s => (Guid?)s.ProjectId));

        // One project needs no set of ids: it is read straight off its index.
        if (projectId is { } project)
        {
            return db.Conversations.Where(c => c.ProjectId == project && projectIds.Contains(c.ProjectId));
        }

        // Two sets of ids joined, not one OR: SQL Server can then seek an index for each instead of
        // reading every conversation.
        IQueryable<Guid> ids = db.Conversations
            .Where(c => c.UserKey == userKey && c.ProjectId == null)
            .Select(c => c.Id)
            .Concat(db.Conversations.Where(c => projectIds.Contains(c.ProjectId)).Select(c => c.Id));

        return db.Conversations.Where(c => ids.Contains(c.Id));
    }

    /// <summary>
    /// Whether the user can take part in someone else's conversation: an active Collaborative share on it, or
    /// ownership of or a Collaborative share on its project. The same rule as
    /// <c>AIConversationAccessService</c>, read inside the caller's transaction. Lock the conversation first;
    /// this locks the project.
    /// </summary>
    internal static async Task<bool> IsCollaboratorAsync(
        this UmbracoAIConversationsDbContext db,
        Guid conversationId,
        Guid? projectId,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        const int collaborative = (int)AIConversationShareScopeMode.Collaborative;

        return await db.ConversationShares.AnyAsync(
                   s => s.ConversationId == conversationId &&
                        s.SharedWithUserKey == userKey &&
                        s.DateRevoked == null &&
                        s.ScopeMode == collaborative,
                   cancellationToken)
               || (projectId is { } id && await db.IsProjectCollaboratorAsync(id, userKey, cancellationToken));
    }

    /// <summary>
    /// Whether the user owns the project or has an active Collaborative share on it. Holds the project row
    /// until the transaction ends.
    /// </summary>
    internal static async Task<bool> IsProjectCollaboratorAsync(
        this UmbracoAIConversationsDbContext db,
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        await db.LockProjectAsync(projectId, cancellationToken);
        return await db.HasProjectCollaboratorAsync(projectId, userKey, cancellationToken);
    }

    /// <summary><see cref="IsProjectCollaboratorAsync"/> without the lock: for reads.</summary>
    internal static async Task<bool> HasProjectCollaboratorAsync(
        this UmbracoAIConversationsDbContext db,
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken)
        => await db.Projects.AnyAsync(p => p.Id == projectId && p.UserKey == userKey, cancellationToken)
           || await db.ProjectShares.AnyAsync(
               s => s.ProjectId == projectId &&
                    s.SharedWithUserKey == userKey &&
                    s.DateRevoked == null &&
                    s.ScopeMode == (int)AIConversationShareScopeMode.Collaborative,
               cancellationToken);
}
