using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;

namespace Umbraco.AI.Agent.Conversations.Extensions;

/// <summary>
/// The row locks and the in-transaction membership check behind writes that depend on who owns or takes part
/// in a conversation.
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

        return await db.Projects.AnyAsync(p => p.Id == projectId && p.UserKey == userKey, cancellationToken)
               || await db.ProjectShares.AnyAsync(
                   s => s.ProjectId == projectId &&
                        s.SharedWithUserKey == userKey &&
                        s.DateRevoked == null &&
                        s.ScopeMode == (int)AIConversationShareScopeMode.Collaborative,
                   cancellationToken);
    }
}
