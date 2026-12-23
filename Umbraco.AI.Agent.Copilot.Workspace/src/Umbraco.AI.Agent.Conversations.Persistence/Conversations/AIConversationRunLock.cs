using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Agent.Conversations.Persistence.Conversations;

/// <summary>
/// EF Core implementation of <see cref="IAIConversationRunLock"/>. Each operation is one conditional update,
/// so the database decides between competing callers.
/// </summary>
/// <remarks>
/// Heartbeats are stamped and judged with the clock of whichever server is asking, so a difference between
/// two servers' clocks lengthens or shortens the stale window by that much.
/// </remarks>
internal sealed class AIConversationRunLock : IAIConversationRunLock
{
    private readonly IEFCoreScopeProvider<UmbracoAIConversationsDbContext> _scopeProvider;
    private readonly TimeProvider _timeProvider;

    public AIConversationRunLock(
        IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopeProvider,
        TimeProvider timeProvider)
    {
        _scopeProvider = scopeProvider;
        _timeProvider = timeProvider;
    }

    public async Task<AIConversationRunLockResult> TryTakeAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        Guid lockId = Guid.NewGuid();
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
        DateTime staleBefore = now - AIConversationRunLockResult.StaleAfter;

        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        AIConversationRunLockResult result = await scope.ExecuteWithContextAsync(async db =>
        {
            // A free lock has no heartbeat.
            int taken = await db.Conversations
                .Where(c => c.Id == conversationId &&
                            (c.ActiveRunHeartbeatAt == null || c.ActiveRunHeartbeatAt <= staleBefore))
                .ExecuteUpdateAsync(
                    s => s.SetProperty(c => c.ActiveRunLockId, lockId)
                        .SetProperty(c => c.ActiveRunUserKey, userKey)
                        .SetProperty(c => c.ActiveRunHeartbeatAt, now),
                    cancellationToken);
            if (taken > 0)
            {
                return new AIConversationRunLockResult(lockId, null);
            }

            Guid? holder = await db.Conversations.AsNoTracking()
                .Where(c => c.Id == conversationId)
                .Select(c => c.ActiveRunUserKey)
                .FirstOrDefaultAsync(cancellationToken);
            return new AIConversationRunLockResult(null, holder);
        });
        scope.Complete();
        return result;
    }

    public async Task<bool> HeartbeatAsync(Guid conversationId, Guid lockId, CancellationToken cancellationToken = default)
    {
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;

        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        int refreshed = await scope.ExecuteWithContextAsync(async db => await db.Conversations
            .Where(c => c.Id == conversationId && c.ActiveRunLockId == lockId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ActiveRunHeartbeatAt, now), cancellationToken));
        scope.Complete();
        return refreshed > 0;
    }

    public async Task ReleaseAsync(Guid conversationId, Guid lockId)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db => await db.Conversations
            .Where(c => c.Id == conversationId && c.ActiveRunLockId == lockId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(c => c.ActiveRunLockId, (Guid?)null)
                    .SetProperty(c => c.ActiveRunUserKey, (Guid?)null)
                    .SetProperty(c => c.ActiveRunHeartbeatAt, (DateTime?)null),
                CancellationToken.None));
        scope.Complete();
    }
}
