using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Extensions;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Agent.Persistence.Memory;

/// <summary>
/// EF Core implementation of <see cref="IAIMemoryRepository"/>.
/// </summary>
internal sealed class EFCoreAIMemoryRepository : IAIMemoryRepository
{
    private readonly IEFCoreScopeProvider<UmbracoAIAgentDbContext> _scopeProvider;

    public EFCoreAIMemoryRepository(IEFCoreScopeProvider<UmbracoAIAgentDbContext> scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    /// <inheritdoc />
    public async Task<AIMemory?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIAgentDbContext> scope = _scopeProvider.CreateScope();

        AIMemoryEntity? entity = await scope.ExecuteWithContextAsync(async db =>
            await db.Memories.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken));

        scope.Complete();

        return entity is null ? null : AIMemoryEntityFactory.BuildDomain(entity);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AIMemory>> GetBySpaceAsync(AIMemorySpace space, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIAgentDbContext> scope = _scopeProvider.CreateScope();

        List<AIMemoryEntity> entities = await scope.ExecuteWithContextAsync(async db =>
            await db.Memories.AsNoTracking()
                .Where(e => e.SpaceType == space.SpaceType && e.SpaceKey == space.SpaceKey && e.AgentId == space.AgentId)
                .OrderBy(e => e.DateCreated)
                .ThenBy(e => e.Id)
                .ToListAsync(cancellationToken));

        scope.Complete();

        return entities.Select(AIMemoryEntityFactory.BuildDomain).ToList();
    }

    /// <inheritdoc />
    public async Task<AIMemory> AddAsync(AIMemory memory, CancellationToken cancellationToken = default)
    {
        if (memory.Id == Guid.Empty)
        {
            memory.Id = Guid.NewGuid();
        }

        using IEfCoreScope<UmbracoAIAgentDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync<object?>(async db =>
        {
            db.Memories.Add(AIMemoryEntityFactory.BuildEntity(memory));
            await db.SaveChangesAsync(cancellationToken);
            return null;
        });

        scope.Complete();

        return memory;
    }

    /// <inheritdoc />
    public async Task<AIMemory> UpdateAsync(AIMemory memory, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIAgentDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync<object?>(async db =>
        {
            await db.BeginWriteAsync<AIMemoryEntity>(cancellationToken);

            AIMemoryEntity existing = await db.Memories.FirstOrDefaultAsync(e => e.Id == memory.Id, cancellationToken)
                ?? throw new InvalidOperationException($"Memory {memory.Id} is not stored.");

            AIMemoryEntityFactory.UpdateEntity(existing, memory);
            await db.SaveChangesAsync(cancellationToken);
            return null;
        });

        scope.Complete();

        return memory;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        int deleted = await DeleteWhereAsync(q => q.Where(e => e.Id == id), cancellationToken);
        return deleted > 0;
    }

    /// <inheritdoc />
    public Task<int> DeleteStaleAsync(AIMemorySpace space, DateTime now, DateTime staleBefore, CancellationToken cancellationToken = default)
    {
        const int replaced = (int)AIMemoryStatus.Replaced;
        const int forgotten = (int)AIMemoryStatus.Forgotten;

        return DeleteWhereAsync(
            q => q.Where(e =>
                e.SpaceType == space.SpaceType && e.SpaceKey == space.SpaceKey && e.AgentId == space.AgentId
                && ((e.ExpiresAt != null && e.ExpiresAt <= now)
                    || ((e.Status == replaced || e.Status == forgotten) && e.DateModified < staleBefore))),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<int> DeleteBySpaceAsync(AIMemorySpace space, CancellationToken cancellationToken = default)
        => DeleteWhereAsync(
            q => q.Where(e => e.SpaceType == space.SpaceType && e.SpaceKey == space.SpaceKey && e.AgentId == space.AgentId),
            cancellationToken);

    /// <inheritdoc />
    public Task<int> DeleteBySpaceKeyAsync(string spaceType, Guid spaceKey, CancellationToken cancellationToken = default)
        => DeleteWhereAsync(q => q.Where(e => e.SpaceType == spaceType && e.SpaceKey == spaceKey), cancellationToken);

    /// <inheritdoc />
    public Task<int> DeleteByAgentAsync(string spaceType, Guid agentId, CancellationToken cancellationToken = default)
        => DeleteWhereAsync(q => q.Where(e => e.SpaceType == spaceType && e.AgentId == agentId), cancellationToken);

    private async Task<int> DeleteWhereAsync(Func<IQueryable<AIMemoryEntity>, IQueryable<AIMemoryEntity>> filter, CancellationToken cancellationToken)
    {
        using IEfCoreScope<UmbracoAIAgentDbContext> scope = _scopeProvider.CreateScope();

        int deleted = await scope.ExecuteWithContextAsync(async db =>
            await filter(db.Memories).ExecuteDeleteAsync(cancellationToken));

        scope.Complete();

        return deleted;
    }
}
