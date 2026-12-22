using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Agent.Conversations.Persistence.Conversations;

/// <summary>
/// EF Core implementation of <see cref="IAIConversationShareRepository"/>.
/// </summary>
internal sealed class EFCoreAIConversationShareRepository : IAIConversationShareRepository
{
    private readonly IEFCoreScopeProvider<UmbracoAIConversationsDbContext> _scopeProvider;

    public EFCoreAIConversationShareRepository(IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    public async Task<(AIConversationShare Share, bool WasCreated)?> SaveAsync(
        AIConversationShare share,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            Guid? ownerKey = await LockAndGetOwnerAsync(db, share.ConversationId, cancellationToken);
            if (ownerKey != share.SharedByUserKey || ownerKey == share.SharedWithUserKey)
            {
                return ((AIConversationShare, bool)?)null;
            }

            var existing = await FindActiveAsync(db, share.ConversationId, share.SharedWithUserKey, cancellationToken);

            if (existing is not null)
            {
                existing.ScopeMode = (int)share.ScopeMode;
                existing.CutoffMessageId = share.CutoffMessageId;
                await db.SaveChangesAsync(cancellationToken);
                return (AIConversationShareEntityFactory.BuildDomain(existing), false);
            }

            var entity = AIConversationShareEntityFactory.BuildEntity(share, Guid.NewGuid(), DateTime.UtcNow);
            db.ConversationShares.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
            return (AIConversationShareEntityFactory.BuildDomain(entity), true);
        });
        scope.Complete();
        return result;
    }

    public async Task<IReadOnlyList<AIConversationShare>> GetActiveByConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var entities = await scope.ExecuteWithContextAsync(async db =>
            await db.ConversationShares.AsNoTracking()
                .Where(e => e.ConversationId == conversationId && e.DateRevoked == null)
                .OrderByDescending(e => e.DateShared)
                .ToListAsync(cancellationToken));
        scope.Complete();
        return entities.Select(AIConversationShareEntityFactory.BuildDomain).ToList();
    }

    public async Task<bool> AnyByConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var any = await scope.ExecuteWithContextAsync(async db =>
            await db.ConversationShares.AsNoTracking()
                .AnyAsync(e => e.ConversationId == conversationId, cancellationToken));
        scope.Complete();
        return any;
    }

    public async Task<AIConversationShare?> GetActiveShareAsync(
        Guid conversationId,
        Guid viewerUserKey,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var entity = await scope.ExecuteWithContextAsync(async db =>
            await db.ConversationShares.AsNoTracking()
                .FirstOrDefaultAsync(
                    e => e.ConversationId == conversationId &&
                         e.SharedWithUserKey == viewerUserKey &&
                         e.DateRevoked == null,
                    cancellationToken));
        scope.Complete();
        return entity is null ? null : AIConversationShareEntityFactory.BuildDomain(entity);
    }

    public async Task<bool> RevokeAsync(
        Guid conversationId,
        Guid ownerUserKey,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var revoked = await scope.ExecuteWithContextAsync(async db =>
        {
            if (await LockAndGetOwnerAsync(db, conversationId, cancellationToken) != ownerUserKey)
            {
                return false;
            }

            var entity = await FindActiveAsync(db, conversationId, userKey, cancellationToken);

            if (entity is null)
            {
                return false;
            }

            entity.DateRevoked = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return true;
        });
        scope.Complete();
        return revoked;
    }

    public async Task<AIConversationLeaveResult> LeaveAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            Guid? ownerKey = await LockAndGetOwnerAsync(db, conversationId, cancellationToken);
            if (ownerKey == userKey)
            {
                return AIConversationLeaveResult.IsOwner;
            }

            var share = await FindActiveAsync(db, conversationId, userKey, cancellationToken);
            if (share is null)
            {
                return AIConversationLeaveResult.NotShared;
            }

            share.DateRevoked = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return AIConversationLeaveResult.Left;
        });
        scope.Complete();
        return result;
    }

    public async Task<IReadOnlyList<Guid>?> RevokeAllAsync(
        Guid conversationId,
        Guid ownerUserKey,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            if (await LockAndGetOwnerAsync(db, conversationId, cancellationToken) != ownerUserKey)
            {
                return null;
            }

            var shares = await db.ConversationShares
                .Where(e => e.ConversationId == conversationId && e.DateRevoked == null)
                .ToListAsync(cancellationToken);

            var now = DateTime.UtcNow;
            shares.ForEach(share => share.DateRevoked = now);
            await db.SaveChangesAsync(cancellationToken);
            return (IReadOnlyList<Guid>?)shares.Select(share => share.SharedWithUserKey).ToList();
        });
        scope.Complete();
        return result;
    }

    public async Task<AIConversationTransferResult> TransferOwnerAsync(
        Guid conversationId,
        Guid currentOwnerUserKey,
        Guid newOwnerUserKey,
        bool leave,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            if (await LockAndGetOwnerAsync(db, conversationId, cancellationToken) != currentOwnerUserKey)
            {
                return AIConversationTransferResult.NotOwner;
            }

            var conversation = await db.Conversations.FirstAsync(e => e.Id == conversationId, cancellationToken);
            if (newOwnerUserKey == currentOwnerUserKey
                || !await db.IsCollaboratorAsync(conversationId, conversation.ProjectId, newOwnerUserKey, cancellationToken))
            {
                return AIConversationTransferResult.NotCollaborator;
            }

            // "Nothing recorded" means the owner, so record the old one before the owner changes.
            await db.Messages
                .Where(m => m.ConversationId == conversationId && m.Role == "user" && m.SenderUserKey == null)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.SenderUserKey, currentOwnerUserKey), cancellationToken);
            await db.ConversationResources
                .Where(r => r.ConversationId == conversationId && r.AddedByUserKey == null)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.AddedByUserKey, currentOwnerUserKey), cancellationToken);
            RecordContextContributor(conversation, currentOwnerUserKey);

            conversation.UserKey = newOwnerUserKey;
            conversation.DateModified = DateTime.UtcNow;
            conversation.Version++;

            var now = DateTime.UtcNow;
            var newOwnerShare = await FindActiveAsync(db, conversationId, newOwnerUserKey, cancellationToken);
            if (newOwnerShare is not null)
            {
                newOwnerShare.DateRevoked = now;
            }

            var oldOwnerShare = await FindActiveAsync(db, conversationId, currentOwnerUserKey, cancellationToken);
            if (leave)
            {
                if (oldOwnerShare is not null)
                {
                    oldOwnerShare.DateRevoked = now;
                }
            }
            else if (oldOwnerShare is not null)
            {
                oldOwnerShare.ScopeMode = (int)AIConversationShareScopeMode.Collaborative;
                oldOwnerShare.CutoffMessageId = null;
            }
            else if (conversation.ProjectId is not { } projectId
                     || !await db.IsProjectCollaboratorAsync(projectId, currentOwnerUserKey, cancellationToken))
            {
                // Someone who takes part through the project needs no share, and would keep it after
                // leaving the project.
                db.ConversationShares.Add(AIConversationShareEntityFactory.BuildEntity(
                    new AIConversationShare
                    {
                        ConversationId = conversationId,
                        SharedWithUserKey = currentOwnerUserKey,
                        SharedByUserKey = newOwnerUserKey,
                        ScopeMode = AIConversationShareScopeMode.Collaborative,
                    },
                    Guid.NewGuid(),
                    now));
            }

            await db.SaveChangesAsync(cancellationToken);
            return AIConversationTransferResult.Transferred;
        });
        scope.Complete();
        return result;
    }

    // Starts a membership change: holds the conversation row, then reads who owns it now. Null when gone.
    private static async Task<Guid?> LockAndGetOwnerAsync(
        UmbracoAIConversationsDbContext db,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        await db.BeginWriteAsync<AIConversationShareEntity>(cancellationToken);
        await db.LockConversationAsync(conversationId, cancellationToken);

        return await db.Conversations.AsNoTracking()
            .Where(e => e.Id == conversationId)
            .Select(e => (Guid?)e.UserKey)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static Task<AIConversationShareEntity?> FindActiveAsync(
        UmbracoAIConversationsDbContext db,
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken)
        => db.ConversationShares.FirstOrDefaultAsync(
            e => e.ConversationId == conversationId &&
                 e.SharedWithUserKey == userKey &&
                 e.DateRevoked == null,
            cancellationToken);

    private static void RecordContextContributor(AIConversationEntity conversation, Guid userKey)
    {
        (IList<Guid> contextIds, IDictionary<Guid, Guid> addedBy) = AttachedContextsJson.Deserialize(conversation.Contexts);

        // Nothing readable: leave the column as it is rather than writing it empty.
        if (contextIds.Count == 0)
        {
            return;
        }

        foreach (Guid contextId in contextIds)
        {
            addedBy.TryAdd(contextId, userKey);
        }

        conversation.Contexts = AttachedContextsJson.Serialize(contextIds, addedBy);
    }

    public async Task<(IReadOnlyList<AISharedConversationSummary> Items, int Total)> GetSharedWithUserPagedAsync(
        Guid viewerUserKey,
        int skip,
        int take,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            // Joined against Conversations so the recipient's "shared with me" list carries the
            // owning conversation's display fields inline — never a follow-up read per row.
            IQueryable<AISharedConversationSummary> query =
                from share in db.ConversationShares.AsNoTracking()
                join conversation in db.Conversations.AsNoTracking()
                    on share.ConversationId equals conversation.Id
                where share.SharedWithUserKey == viewerUserKey && share.DateRevoked == null
                select new AISharedConversationSummary
                {
                    ConversationId = conversation.Id,
                    Title = conversation.Title,
                    OwnerUserKey = conversation.UserKey,
                    ScopeMode = (AIConversationShareScopeMode)share.ScopeMode,
                    DateShared = share.DateShared,
                };

            // Title-only match (never message content) — matching message content would let a
            // search hit/miss leak whether a word exists past a Snapshot share's cutoff, see
            // IAIConversationShareRepository's doc comment on this parameter.
            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.ToLower();
                query = query.Where(summary => summary.Title != null && summary.Title.ToLower().Contains(s));
            }

            var total = await query.CountAsync(cancellationToken);

            var items = await query
                .OrderByDescending(summary => summary.DateShared)
                .Skip(skip)
                .Take(take)
                .ToListAsync(cancellationToken);

            return (items, total);
        });
        scope.Complete();
        return result;
    }
}
