using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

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
    private readonly ILogger<EFCoreAIConversationShareRepository> _logger;

    public EFCoreAIConversationShareRepository(IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopeProvider,
        ILogger<EFCoreAIConversationShareRepository>? logger = null)
    {
        _scopeProvider = scopeProvider;
        _logger = logger ?? NullLogger<EFCoreAIConversationShareRepository>.Instance;
    }

    public async Task<(AIConversationShare Share, bool WasCreated)?> SaveAsync(
        AIConversationShare share,
        CancellationToken cancellationToken = default)
    {
        var result = await SaveCoreAsync(share, cancellationToken);
        if (result is { WasCreated: false })
        {
            await _scopeProvider.CloseUnanswerableApprovalsAsync(share.ConversationId, _logger);
        }

        return result;
    }

    private async Task<(AIConversationShare Share, bool WasCreated)?> SaveCoreAsync(
        AIConversationShare share,
        CancellationToken cancellationToken)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            var conversation = await LockAndCheckOwnerAsync(db, share.ConversationId, share.SharedByUserKey, cancellationToken);

            // Its starter is never a recipient, including while someone stands in for them.
            if (conversation is not { IsOwner: true } || conversation.Value.StarterUserKey == share.SharedWithUserKey
                || share.SharedByUserKey == share.SharedWithUserKey)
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
        var result = await RevokeCoreAsync(conversationId, ownerUserKey, userKey, cancellationToken);
        if (result)
        {
            await _scopeProvider.CloseUnanswerableApprovalsAsync(conversationId, _logger);
        }

        return result;
    }

    private async Task<bool> RevokeCoreAsync(
        Guid conversationId,
        Guid ownerUserKey,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var revoked = await scope.ExecuteWithContextAsync(async db =>
        {
            if (await LockAndCheckOwnerAsync(db, conversationId, ownerUserKey, cancellationToken) is not { IsOwner: true })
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
        var result = await LeaveCoreAsync(conversationId, userKey, cancellationToken);
        if (result == AIConversationLeaveResult.Left)
        {
            await _scopeProvider.CloseUnanswerableApprovalsAsync(conversationId, _logger);
        }

        return result;
    }

    private async Task<AIConversationLeaveResult> LeaveCoreAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            if (await LockAndCheckOwnerAsync(db, conversationId, userKey, cancellationToken) is { IsOwner: true })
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
        var result = await RevokeAllCoreAsync(conversationId, ownerUserKey, cancellationToken);
        if (result is { Count: > 0 })
        {
            await _scopeProvider.CloseUnanswerableApprovalsAsync(conversationId, _logger);
        }

        return result;
    }

    private async Task<IReadOnlyList<Guid>?> RevokeAllCoreAsync(
        Guid conversationId,
        Guid ownerUserKey,
        CancellationToken cancellationToken)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            if (await LockAndCheckOwnerAsync(db, conversationId, ownerUserKey, cancellationToken) is not { IsOwner: true })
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
            // Only the starter hands a chat over, not whoever is standing in for them.
            if (await LockAndCheckOwnerAsync(db, conversationId, currentOwnerUserKey, cancellationToken) is not { IsOwner: true } held
                || held.StarterUserKey != currentOwnerUserKey)
            {
                return AIConversationTransferResult.NotOwner;
            }

            var conversation = await db.Conversations.FirstAsync(e => e.Id == conversationId, cancellationToken);

            // A chat in a project needs a new owner who takes part in the project: a share on the chat alone
            // would leave the project's owner standing in at once.
            if (newOwnerUserKey == currentOwnerUserKey
                || !(conversation.ProjectId is { } chatProjectId
                    ? await db.IsProjectCollaboratorAsync(chatProjectId, newOwnerUserKey, cancellationToken)
                    : await db.IsCollaboratorAsync(conversationId, null, newOwnerUserKey, cancellationToken)))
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
            conversation.Contexts = AttachedContextsJson.RecordMissingContributor(conversation.Contexts, currentOwnerUserKey);

            conversation.SessionStateJson = AIConversationSessionStates.KeepUnderOwner(conversation.SessionStateJson, currentOwnerUserKey);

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
            // Handing a chat over gives up what was asked for as its owner, even by someone who stays on. In
            // this transaction, as they may keep their access.
            await db.CloseOpenApprovalsAsync(conversationId, currentOwnerUserKey, cancellationToken);
            return AIConversationTransferResult.Transferred;
        });
        scope.Complete();
        return result;
    }

    // Starts a membership change: holds the conversation row, then reads who started it and whether the user
    // has the owner's controls on it now. Null when gone.
    private static async Task<(Guid StarterUserKey, bool IsOwner)?> LockAndCheckOwnerAsync(
        UmbracoAIConversationsDbContext db,
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        await db.BeginWriteAsync<AIConversationShareEntity>(cancellationToken);
        await db.LockConversationAsync(conversationId, cancellationToken);

        var chat = await db.Conversations.AsNoTracking()
            .Where(e => e.Id == conversationId)
            .Select(e => new { e.UserKey, e.ProjectId })
            .FirstOrDefaultAsync(cancellationToken);

        return chat is null
            ? null
            : (chat.UserKey, await db.IsConversationOwnerAsync(chat.ProjectId, chat.UserKey, userKey, cancellationToken));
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

    public async Task<(IReadOnlyList<AISharedConversationSummary> Items, int Total)> GetSharedWithUserPagedAsync(
        Guid viewerUserKey,
        int skip,
        int take,
        string? search = null,
        bool includeArchived = false,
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
                    && (includeArchived || (!conversation.IsArchived && !db.UserStates.Any(u =>
                        u.ConversationId == conversation.Id && u.UserKey == viewerUserKey && u.IsArchived)))
                select new AISharedConversationSummary
                {
                    ConversationId = conversation.Id,
                    Title = conversation.Title,
                    OwnerUserKey = conversation.UserKey,
                    ScopeMode = (AIConversationShareScopeMode)share.ScopeMode,
                    DateShared = share.DateShared,
                    IsPinned = db.UserStates.Any(u =>
                        u.ConversationId == conversation.Id && u.UserKey == viewerUserKey && u.IsPinned),
                    IsArchived = conversation.IsArchived || db.UserStates.Any(u =>
                        u.ConversationId == conversation.Id && u.UserKey == viewerUserKey && u.IsArchived),
                    IsArchivedForEveryone = conversation.IsArchived,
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
                .ThenByDescending(summary => summary.ConversationId)
                .Skip(skip)
                .Take(take)
                .ToListAsync(cancellationToken);

            return (items, total);
        });
        scope.Complete();
        return result;
    }
}
