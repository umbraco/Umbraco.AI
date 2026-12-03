using System.Collections.Concurrent;

using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Versioning;
using Umbraco.Cms.Core.Models;

namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// In-memory implementation of <see cref="IAIAgentRepository"/> for testing and fallback scenarios.
/// </summary>
internal sealed class InMemoryAIAgentRepository : IAIAgentRepository
{
    private readonly ConcurrentDictionary<Guid, AIAgent> _agents = new();

    /// <inheritdoc />
    public Task<AIAgent?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _agents.TryGetValue(id, out var agent);
        return Task.FromResult(agent);
    }

    /// <inheritdoc />
    public Task<AIAgent?> GetByAliasAsync(string alias, CancellationToken cancellationToken = default)
    {
        var agent = _agents.Values.FirstOrDefault(p =>
            p.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(agent);
    }

    /// <inheritdoc />
    public Task<IEnumerable<AIAgent>> GetAllAsync(
        IReadOnlyCollection<Guid>? usableByGroupKeys = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<AIAgent>>(_agents.Values.Where(a => IsUsableBy(a, usableByGroupKeys)).ToList());

    private static bool IsUsableBy(AIAgent agent, IReadOnlyCollection<Guid>? groupKeys)
        => groupKeys is null
           || agent.AllowedUserGroupIds.Count == 0
           || agent.AllowedUserGroupIds.Any(groupKeys.Contains);

    /// <inheritdoc />
    public Task<IEnumerable<AIAgent>> GetByProfileAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        var agents = _agents.Values
            .Where(p => p.ProfileId == profileId)
            .ToList();
        return Task.FromResult<IEnumerable<AIAgent>>(agents);
    }

    /// <inheritdoc />
    public Task<(IEnumerable<AIAgent> Items, int Total)> GetPagedAsync(
        int skip,
        int take,
        string? filter = null,
        Guid? profileId = null,
        string? surfaceId = null,
        bool? isActive = null,
        AIAgentType? agentType = null,
        IReadOnlyCollection<Guid>? usableByGroupKeys = null,
        IReadOnlyCollection<string>? installedTemplateIds = null,
        CancellationToken cancellationToken = default)
    {
        var query = _agents.Values.Where(p => IsUsableBy(p, usableByGroupKeys));

        if (!string.IsNullOrWhiteSpace(filter))
        {
            query = query.Where(p =>
                p.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                p.Alias.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        if (profileId.HasValue)
        {
            query = query.Where(p => p.ProfileId == profileId.Value);
        }

        if (!string.IsNullOrWhiteSpace(surfaceId))
        {
            query = query.Where(p => p.SurfaceIds.Contains(surfaceId, StringComparer.OrdinalIgnoreCase));
        }

        if (isActive.HasValue)
        {
            query = query.Where(p => p.IsActive == isActive.Value);
        }

        if (agentType.HasValue)
        {
            query = query.Where(p => p.AgentType == agentType.Value);
        }

        query = query.Where(p => IsTemplateInstalled(p, installedTemplateIds));

        var total = query.Count();
        var items = query
            .OrderBy(p => p.Name)
            .Skip(skip)
            .Take(take)
            .ToList();

        return Task.FromResult((Items: (IEnumerable<AIAgent>)items, Total: total));
    }

    /// <inheritdoc />
    public Task<IEnumerable<AIAgent>> GetBySurfaceAsync(
        string surfaceId,
        IReadOnlyCollection<Guid>? usableByGroupKeys = null,
        IReadOnlyCollection<string>? installedTemplateIds = null,
        CancellationToken cancellationToken = default)
    {
        var agents = _agents.Values
            .Where(p => p.SurfaceIds.Contains(surfaceId, StringComparer.OrdinalIgnoreCase)
                && IsUsableBy(p, usableByGroupKeys)
                && IsTemplateInstalled(p, installedTemplateIds))
            .ToList();
        return Task.FromResult<IEnumerable<AIAgent>>(agents);
    }

    private static bool IsTemplateInstalled(AIAgent agent, IReadOnlyCollection<string>? installedTemplateIds)
        => installedTemplateIds is null
            || agent.TemplateId is null
            || installedTemplateIds.Contains(agent.TemplateId, StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public Task<AIAgent> SaveAsync(AIAgent agent, Guid? userId = null, CancellationToken cancellationToken = default)
    {
        _agents[agent.Id] = agent;
        return Task.FromResult(agent);
    }

    /// <inheritdoc />
    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(_agents.TryRemove(id, out _));

    /// <inheritdoc />
    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(_agents.ContainsKey(id));

    /// <inheritdoc />
    public Task<bool> ExistsWithProfileIdAsync(Guid profileId, CancellationToken cancellationToken = default)
        => Task.FromResult(_agents.Values.Any(a => a.ProfileId == profileId));

    /// <inheritdoc />
    public Task<bool> AliasExistsAsync(string alias, Guid? excludeId = null, CancellationToken cancellationToken = default)
    {
        var exists = _agents.Values.Any(p =>
            p.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase) &&
            (!excludeId.HasValue || p.Id != excludeId.Value));
        return Task.FromResult(exists);
    }

    /// <inheritdoc />
    public Task<IEnumerable<AIEntityVersion>> GetVersionHistoryAsync(
        Guid agentId,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        // In-memory repository doesn't track version history
        return Task.FromResult<IEnumerable<AIEntityVersion>>([]);
    }

    /// <inheritdoc />
    public Task<AIAgent?> GetVersionSnapshotAsync(
        Guid agentId,
        int version,
        CancellationToken cancellationToken = default)
    {
        // In-memory repository doesn't track version history
        return Task.FromResult<AIAgent?>(null);
    }
}
