using System.Collections.Concurrent;

namespace Umbraco.AI.Core.PersonalContext;

/// <summary>
/// In-memory fallback until the persistence package replaces it, like the other in-memory repositories.
/// </summary>
internal sealed class InMemoryAIPersonalContextRepository : IAIPersonalContextRepository
{
    private readonly ConcurrentDictionary<Guid, AIPersonalContext> _store = new();

    /// <inheritdoc />
    public Task<AIPersonalContext?> GetByUserKeyAsync(Guid userKey, CancellationToken cancellationToken = default)
        => Task.FromResult(_store.TryGetValue(userKey, out AIPersonalContext? set) ? set : null);

    /// <inheritdoc />
    public Task<bool> ResourceIdsOwnedByOtherUserExistAsync(Guid userKey, IReadOnlyCollection<Guid> resourceIds, CancellationToken cancellationToken = default)
        => Task.FromResult(_store.Values
            .Where(s => s.UserKey != userKey)
            .Any(s => s.Resources.Any(r => resourceIds.Contains(r.Id))));

    /// <inheritdoc />
    public Task<AIPersonalContext> SaveAsync(AIPersonalContext personalContext, CancellationToken cancellationToken = default)
    {
        personalContext.DateModified = DateTime.UtcNow;
        _store[personalContext.UserKey] = personalContext;
        return Task.FromResult(personalContext);
    }

    /// <inheritdoc />
    public Task DeleteByUserKeyAsync(Guid userKey, CancellationToken cancellationToken = default)
    {
        _store.TryRemove(userKey, out _);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task RemoveContextIdAsync(Guid contextId, CancellationToken cancellationToken = default)
    {
        foreach (AIPersonalContext set in _store.Values.Where(s => s.ContextIds.Contains(contextId)))
        {
            set.ContextIds = set.ContextIds.Where(id => id != contextId).ToList();
        }

        return Task.CompletedTask;
    }
}
