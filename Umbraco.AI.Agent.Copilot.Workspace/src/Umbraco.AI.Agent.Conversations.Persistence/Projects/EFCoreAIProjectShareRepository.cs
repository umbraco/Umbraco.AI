using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Agent.Conversations.Persistence.Projects;

/// <summary>
/// EF Core implementation of <see cref="IAIProjectShareRepository"/>.
/// </summary>
internal sealed class EFCoreAIProjectShareRepository : IAIProjectShareRepository
{
    private readonly IEFCoreScopeProvider<UmbracoAIConversationsDbContext> _scopeProvider;
    private readonly ILogger<EFCoreAIProjectShareRepository> _logger;

    public EFCoreAIProjectShareRepository(IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopeProvider,
        ILogger<EFCoreAIProjectShareRepository>? logger = null)
    {
        _scopeProvider = scopeProvider;
        _logger = logger ?? NullLogger<EFCoreAIProjectShareRepository>.Instance;
    }

    public async Task<AIProjectShare?> GetActiveShareAsync(
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var entity = await scope.ExecuteWithContextAsync(async db =>
            await db.ProjectShares.AsNoTracking()
                .FirstOrDefaultAsync(
                    e => e.ProjectId == projectId &&
                         e.SharedWithUserKey == userKey &&
                         e.DateRevoked == null,
                    cancellationToken));
        scope.Complete();
        return entity is null ? null : BuildDomain(entity);
    }

    public async Task<(AIProjectShare Share, bool WasCreated)?> SaveAsync(
        AIProjectShare share,
        CancellationToken cancellationToken = default)
    {
        var result = await SaveCoreAsync(share, cancellationToken);
        if (result is { WasCreated: false })
        {
            await _scopeProvider.CloseUnanswerableApprovalsInProjectAsync(share.ProjectId, _logger);
        }

        return result;
    }

    private async Task<(AIProjectShare Share, bool WasCreated)?> SaveCoreAsync(
        AIProjectShare share,
        CancellationToken cancellationToken)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            Guid? ownerKey = await LockAndGetOwnerAsync(db, share.ProjectId, cancellationToken);
            if (ownerKey != share.SharedByUserKey || ownerKey == share.SharedWithUserKey)
            {
                return ((AIProjectShare, bool)?)null;
            }

            var existing = await FindActiveAsync(db, share.ProjectId, share.SharedWithUserKey, cancellationToken);
            if (existing is not null)
            {
                existing.ScopeMode = (int)share.ScopeMode;
                await db.SaveChangesAsync(cancellationToken);
                return (BuildDomain(existing), false);
            }

            var entity = NewEntity(
                share.ProjectId, share.SharedWithUserKey, share.SharedByUserKey, share.ScopeMode, DateTime.UtcNow);
            db.ProjectShares.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
            return (BuildDomain(entity), true);
        });
        scope.Complete();
        return result;
    }

    public async Task<(IReadOnlyList<AISharedProjectSummary> Items, int Total)> GetSharedWithUserPagedAsync(
        Guid userKey,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            var query =
                from share in db.ProjectShares.AsNoTracking()
                join project in db.Projects.AsNoTracking() on share.ProjectId equals project.Id
                where share.SharedWithUserKey == userKey &&
                      share.DateRevoked == null &&
                      (share.ScopeMode == (int)AIConversationShareScopeMode.Collaborative ||
                       share.ScopeMode == (int)AIConversationShareScopeMode.Live) &&
                      project.UserKey != userKey
                select new { share, project };

            var total = await query.CountAsync(cancellationToken);

            var items = await query
                .OrderByDescending(row => row.share.DateShared)
                .ThenBy(row => row.project.Id)
                .Skip(skip)
                .Take(take)
                .Select(row => new AISharedProjectSummary
                {
                    ProjectId = row.project.Id,
                    Name = row.project.Name,
                    OwnerUserKey = row.project.UserKey,
                    ScopeMode = (AIConversationShareScopeMode)row.share.ScopeMode,
                    DateShared = row.share.DateShared,
                })
                .ToListAsync(cancellationToken);

            return ((IReadOnlyList<AISharedProjectSummary>)items, total);
        });
        scope.Complete();
        return result;
    }

    public async Task<IReadOnlyList<AIProjectShare>> GetActiveByProjectAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var entities = await scope.ExecuteWithContextAsync(async db =>
            await db.ProjectShares.AsNoTracking()
                .Where(e => e.ProjectId == projectId && e.DateRevoked == null)
                .OrderByDescending(e => e.DateShared)
                .ToListAsync(cancellationToken));
        scope.Complete();
        return entities.Select(BuildDomain).ToList();
    }

    public async Task<bool> RevokeAsync(
        Guid projectId,
        Guid ownerUserKey,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var result = await RevokeCoreAsync(projectId, ownerUserKey, userKey, cancellationToken);
        if (result)
        {
            await _scopeProvider.CloseUnanswerableApprovalsInProjectAsync(projectId, _logger);
        }

        return result;
    }

    private async Task<bool> RevokeCoreAsync(
        Guid projectId,
        Guid ownerUserKey,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var revoked = await scope.ExecuteWithContextAsync(async db =>
        {
            if (await LockAndGetOwnerAsync(db, projectId, cancellationToken) != ownerUserKey)
            {
                return false;
            }

            var share = await FindActiveAsync(db, projectId, userKey, cancellationToken);
            if (share is null)
            {
                return false;
            }

            share.DateRevoked = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return true;
        });
        scope.Complete();
        return revoked;
    }

    public async Task<AIConversationLeaveResult> LeaveAsync(
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var result = await LeaveCoreAsync(projectId, userKey, cancellationToken);
        if (result == AIConversationLeaveResult.Left)
        {
            await _scopeProvider.CloseUnanswerableApprovalsInProjectAsync(projectId, _logger);
        }

        return result;
    }

    private async Task<AIConversationLeaveResult> LeaveCoreAsync(
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            if (await LockAndGetOwnerAsync(db, projectId, cancellationToken) == userKey)
            {
                return AIConversationLeaveResult.IsOwner;
            }

            var share = await FindActiveAsync(db, projectId, userKey, cancellationToken);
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
        Guid projectId,
        Guid ownerUserKey,
        CancellationToken cancellationToken = default)
    {
        var result = await RevokeAllCoreAsync(projectId, ownerUserKey, cancellationToken);
        if (result is { Count: > 0 })
        {
            await _scopeProvider.CloseUnanswerableApprovalsInProjectAsync(projectId, _logger);
        }

        return result;
    }

    private async Task<IReadOnlyList<Guid>?> RevokeAllCoreAsync(
        Guid projectId,
        Guid ownerUserKey,
        CancellationToken cancellationToken)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            if (await LockAndGetOwnerAsync(db, projectId, cancellationToken) != ownerUserKey)
            {
                return null;
            }

            var shares = await db.ProjectShares
                .Where(e => e.ProjectId == projectId && e.DateRevoked == null)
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
        Guid projectId,
        Guid currentOwnerUserKey,
        Guid newOwnerUserKey,
        bool leave,
        CancellationToken cancellationToken = default)
    {
        var result = await TransferOwnerCoreAsync(projectId, currentOwnerUserKey, newOwnerUserKey, leave, cancellationToken);
        if (result == AIConversationTransferResult.Transferred)
        {
            await _scopeProvider.CloseUnanswerableApprovalsInProjectAsync(projectId, _logger);
        }

        return result;
    }

    private async Task<AIConversationTransferResult> TransferOwnerCoreAsync(
        Guid projectId,
        Guid currentOwnerUserKey,
        Guid newOwnerUserKey,
        bool leave,
        CancellationToken cancellationToken)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            if (await LockAndGetOwnerAsync(db, projectId, cancellationToken) != currentOwnerUserKey)
            {
                return AIConversationTransferResult.NotOwner;
            }

            if (newOwnerUserKey == currentOwnerUserKey
                || !await db.IsProjectCollaboratorAsync(projectId, newOwnerUserKey, cancellationToken))
            {
                return AIConversationTransferResult.NotCollaborator;
            }

            var project = await db.Projects.FirstAsync(e => e.Id == projectId, cancellationToken);

            // "Nothing recorded" means the owner, so record the old one before the owner changes.
            await db.ProjectResources
                .Where(r => r.ProjectId == projectId && r.AddedByUserKey == null)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.AddedByUserKey, currentOwnerUserKey), cancellationToken);
            project.Contexts = AttachedContextsJson.RecordMissingContributor(project.Contexts, currentOwnerUserKey);

            project.UserKey = newOwnerUserKey;
            project.DateModified = DateTime.UtcNow;
            project.Version++;

            var now = DateTime.UtcNow;
            var newOwnerShare = await FindActiveAsync(db, projectId, newOwnerUserKey, cancellationToken);
            if (newOwnerShare is not null)
            {
                newOwnerShare.DateRevoked = now;
            }

            // An owner never has a share of their own project, so there is none to change or revoke.
            if (!leave)
            {
                db.ProjectShares.Add(NewEntity(
                    projectId, currentOwnerUserKey, newOwnerUserKey, AIConversationShareScopeMode.Collaborative, now));
            }

            await db.SaveChangesAsync(cancellationToken);
            return AIConversationTransferResult.Transferred;
        });
        scope.Complete();
        return result;
    }

    // Starts a membership change: holds the project row, then reads who owns it now. Null when gone.
    private static async Task<Guid?> LockAndGetOwnerAsync(
        UmbracoAIConversationsDbContext db,
        Guid projectId,
        CancellationToken cancellationToken)
    {
        await db.BeginWriteAsync<AIProjectShareEntity>(cancellationToken);
        await db.LockProjectAsync(projectId, cancellationToken);

        return await db.Projects.AsNoTracking()
            .Where(e => e.Id == projectId)
            .Select(e => (Guid?)e.UserKey)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static Task<AIProjectShareEntity?> FindActiveAsync(
        UmbracoAIConversationsDbContext db,
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken)
        => db.ProjectShares.FirstOrDefaultAsync(
            e => e.ProjectId == projectId &&
                 e.SharedWithUserKey == userKey &&
                 e.DateRevoked == null,
            cancellationToken);

    private static AIProjectShareEntity NewEntity(
        Guid projectId,
        Guid sharedWithUserKey,
        Guid sharedByUserKey,
        AIConversationShareScopeMode scopeMode,
        DateTime dateShared) => new()
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            SharedWithUserKey = sharedWithUserKey,
            SharedByUserKey = sharedByUserKey,
            ScopeMode = (int)scopeMode,
            DateShared = dateShared,
        };

    private static AIProjectShare BuildDomain(AIProjectShareEntity entity) => new()
    {
        Id = entity.Id,
        ProjectId = entity.ProjectId,
        SharedWithUserKey = entity.SharedWithUserKey,
        SharedByUserKey = entity.SharedByUserKey,
        ScopeMode = (AIConversationShareScopeMode)entity.ScopeMode,
        DateShared = entity.DateShared,
        DateRevoked = entity.DateRevoked,
    };
}
