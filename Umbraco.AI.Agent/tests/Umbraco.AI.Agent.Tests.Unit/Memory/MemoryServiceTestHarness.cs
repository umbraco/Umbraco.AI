using Moq;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

/// <summary>
/// An in-memory <see cref="IAIMemoryRepository"/> that stores and returns copies, like a database does.
/// </summary>
internal sealed class FakeAIMemoryRepository : IAIMemoryRepository
{
    private readonly List<AIMemory> _rows = [];

    public IReadOnlyList<AIMemory> Stored => _rows.Select(Copy).ToList();

    public int ActiveCount(AIMemorySpace space)
        => _rows.Count(m => InSpace(m, space) && m.Status == AIMemoryStatus.Active);

    /// <summary>
    /// Every stored field of every row, to compare "nothing changed".
    /// </summary>
    public IReadOnlyList<string> Snapshot()
        => _rows.OrderBy(m => m.Id)
            .Select(m => $"{m.Id}|{m.SpaceType}|{m.SpaceKey}|{m.AgentId}|{m.Text}|{m.Status}|{m.ReplacedById}|{m.DateModified:O}")
            .ToList();

    public AIMemory? Find(Guid id) => _rows.Where(m => m.Id == id).Select(Copy).FirstOrDefault();

    public AIMemory Seed(
        AIMemorySpace space,
        AIMemoryStatus status = AIMemoryStatus.Active,
        string? text = null,
        AIMemoryKind kind = AIMemoryKind.Fact,
        DateTime? dateModified = null,
        DateTime? expiresAt = null,
        Guid? replacedById = null,
        Guid? createdByUserKey = null)
    {
        var modified = dateModified ?? DateTime.UtcNow;
        var memory = new AIMemory
        {
            Id = Guid.NewGuid(),
            SpaceType = space.SpaceType,
            SpaceKey = space.SpaceKey,
            AgentId = space.AgentId,
            Text = text ?? $"memory {Guid.NewGuid():N}",
            Kind = kind,
            Status = status,
            HoldReason = status == AIMemoryStatus.Held ? "echoes-content" : null,
            ReplacedById = replacedById,
            ExpiresAt = expiresAt,
            LastConfirmedAt = modified,
            CreatedByUserKey = createdByUserKey ?? space.SpaceKey,
            DateCreated = modified,
            DateModified = modified
        };
        _rows.Add(memory);
        return Copy(memory);
    }

    public void SeedMany(AIMemorySpace space, int count, AIMemoryStatus status = AIMemoryStatus.Active)
    {
        for (var i = 0; i < count; i++)
        {
            Seed(space, status);
        }
    }

    public Task<AIMemory?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(Find(id));

    public Task<IReadOnlyList<AIMemory>> GetBySpaceAsync(AIMemorySpace space, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<AIMemory>>(_rows.Where(m => InSpace(m, space)).OrderBy(m => m.DateCreated).Select(Copy).ToList());

    public Task<AIMemory> AddAsync(AIMemory memory, CancellationToken cancellationToken = default)
    {
        _rows.Add(Copy(memory));
        return Task.FromResult(memory);
    }

    public Task<AIMemory> UpdateAsync(AIMemory memory, CancellationToken cancellationToken = default)
    {
        _rows[_rows.FindIndex(m => m.Id == memory.Id)] = Copy(memory);
        return Task.FromResult(memory);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(_rows.RemoveAll(m => m.Id == id) > 0);

    public Task<int> DeleteStaleAsync(AIMemorySpace space, DateTime now, DateTime staleBefore, CancellationToken cancellationToken = default)
        => Task.FromResult(_rows.RemoveAll(m => InSpace(m, space)
            && ((m.ExpiresAt != null && m.ExpiresAt <= now)
                || (m.Status is AIMemoryStatus.Replaced or AIMemoryStatus.Forgotten && m.DateModified < staleBefore))));

    public Task<int> DeleteBySpaceAsync(AIMemorySpace space, CancellationToken cancellationToken = default)
        => Task.FromResult(_rows.RemoveAll(m => InSpace(m, space)));

    public Task<int> DeleteBySpaceKeyAsync(string spaceType, Guid spaceKey, CancellationToken cancellationToken = default)
        => Task.FromResult(_rows.RemoveAll(m => m.SpaceType == spaceType && m.SpaceKey == spaceKey));

    public Task<int> DeleteByAgentAsync(string spaceType, Guid agentId, CancellationToken cancellationToken = default)
        => Task.FromResult(_rows.RemoveAll(m => m.SpaceType == spaceType && m.AgentId == agentId));

    private static bool InSpace(AIMemory m, AIMemorySpace space)
        => m.SpaceType == space.SpaceType && m.SpaceKey == space.SpaceKey && m.AgentId == space.AgentId;

    private static AIMemory Copy(AIMemory m) => new()
    {
        Id = m.Id,
        SpaceType = m.SpaceType,
        SpaceKey = m.SpaceKey,
        AgentId = m.AgentId,
        Text = m.Text,
        Kind = m.Kind,
        Status = m.Status,
        HoldReason = m.HoldReason,
        ReplacedById = m.ReplacedById,
        ExpiresAt = m.ExpiresAt,
        LastConfirmedAt = m.LastConfirmedAt,
        CreatedByUserKey = m.CreatedByUserKey,
        DateCreated = m.DateCreated,
        DateModified = m.DateModified
    };
}

/// <summary>
/// The real <see cref="AIMemoryService"/> over a <see cref="FakeAIMemoryRepository"/>, the real default
/// space resolver, and a mocked event aggregator.
/// </summary>
internal sealed class MemoryServiceHarness
{
    private readonly Mock<IEventAggregator> _events = new();
    private readonly List<IAIMemorySaveCheck> _saveChecks = [new AIMemoryRulesCheck()];

    public MemoryServiceHarness(params IAIMemorySpaceResolver[] extraResolvers)
    {
        // Extra resolvers go first and the built-in fallback last, as an add-on's InsertBefore leaves them.
        var resolvers = new AIMemorySpaceResolverCollection(() => [.. extraResolvers, new UserAgentMemorySpaceResolver()]);

        var effective = new Mock<IAIEffectiveMemoryResolver>();
        effective.Setup(e => e.ResolveAsync(It.IsAny<AIAgentMemoryMode>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIAgentMemoryMode mode, Guid _, CancellationToken _) =>
            {
                var uses = mode == AIAgentMemoryMode.WorkAndPerson && PersonalSwitchOn && Policy != AIPersonalMemoryPolicy.NotAllowed;
                return new AIEffectiveMemory(
                    uses ? AIAgentMemoryMode.WorkAndPerson : mode == AIAgentMemoryMode.Off ? AIAgentMemoryMode.Off : AIAgentMemoryMode.Work,
                    new AIMemoryInputs(mode, true, Policy, PersonalSwitchOn));
            });

        Service = new AIMemoryService(Repository, resolvers, effective.Object, _events.Object, new AIMemorySaveCheckCollection(() => _saveChecks));
    }

    public FakeAIMemoryRepository Repository { get; } = new();

    public AIMemoryService Service { get; }

    /// <summary>Adds a check after the rules, as the Decision check does.</summary>
    public void AddSaveCheck(IAIMemorySaveCheck check) => _saveChecks.Add(check);

    public bool PersonalSwitchOn { get; set; } = true;

    public AIPersonalMemoryPolicy Policy { get; set; } = AIPersonalMemoryPolicy.Allowed;

    public Guid UserKey { get; } = Guid.NewGuid();

    public Guid AgentId { get; } = Guid.NewGuid();

    public AIMemorySpace AboutYou => new(AIMemorySpaceTypes.User, UserKey);

    public AIMemorySpace PrivateSpace => new(AIMemorySpaceTypes.UserAgent, UserKey, AgentId);

    public List<TNotification> Captured<TNotification>() where TNotification : class, INotification
    {
        var captured = new List<TNotification>();
        _events.Setup(e => e.PublishAsync(It.IsAny<TNotification>(), It.IsAny<CancellationToken>()))
            .Callback<TNotification, CancellationToken>((n, _) => captured.Add(n))
            .Returns(Task.CompletedTask);
        return captured;
    }

    public void CancelSaving()
        => _events.Setup(e => e.PublishAsync(It.IsAny<AIMemorySavingNotification>(), It.IsAny<CancellationToken>()))
            .Callback<AIMemorySavingNotification, CancellationToken>((n, _) => n.Cancel = true)
            .Returns(Task.CompletedTask);

    public void CancelDeleting()
        => _events.Setup(e => e.PublishAsync(It.IsAny<AIMemoryDeletingNotification>(), It.IsAny<CancellationToken>()))
            .Callback<AIMemoryDeletingNotification, CancellationToken>((n, _) => n.Cancel = true)
            .Returns(Task.CompletedTask);

    public Task<Umbraco.Cms.Core.Attempt<AIMemory?, AIMemoryOperationStatus>> Save(
        string text,
        AIMemorySpace? space = null,
        AIMemoryKind kind = AIMemoryKind.Fact,
        string? holdReason = null,
        params Guid[] replaces)
        => Service.SaveMemoryAsync(
            new AIMemorySaveRequest { Space = space ?? PrivateSpace, Text = text, Kind = kind, HoldReason = holdReason, Replaces = replaces },
            UserKey);
}
