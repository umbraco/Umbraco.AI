using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Controllers;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Mapping;
using Umbraco.AI.Core.Settings;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

/// <summary>
/// The memory Management API controllers over the real <see cref="AIMemoryService"/>, the real
/// <see cref="AIEffectiveMemoryResolver"/> and the real default save checks, with an in-memory repository, an
/// in-memory personal switch and mocked settings, agents and users.
/// </summary>
internal sealed class MemoryApiHarness
{
    private readonly Mock<IBackOfficeSecurityAccessor> _security = new();
    private readonly Mock<IBackOfficeSecurity> _backOfficeSecurity = new();
    private readonly Mock<IUserService> _users = new();
    private readonly Mock<IAIAgentService> _agents = new();
    private readonly Mock<IAISettingsService> _settings = new();
    private readonly List<AIAgent> _agentList = [];
    private readonly AIMemorySpaceResolverCollection _resolvers;
    private readonly UmbracoMapper _mapper;
    private readonly List<IAIMemorySaveCheck> _saveChecks = [new AIMemoryRulesCheck()];

    public MemoryApiHarness(params IAIMemorySpaceResolver[] extraResolvers)
    {
        _resolvers = new AIMemorySpaceResolverCollection(() => [.. extraResolvers, new UserAgentMemorySpaceResolver()]);
        _mapper = new UmbracoMapper(
            new MapDefinitionCollection(() => new IMapDefinition[] { new MemoryMapDefinition() }),
            TestCoreScopeProvider.Create(),
            NullLogger<UmbracoMapper>.Instance);

        _settings.Setup(s => s.GetSettingValueAsync<bool>(AIMemorySettings.EnabledKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => SiteEnabled);
        _settings.Setup(s => s.GetSettingValueAsync<AIPersonalMemoryPolicy>(AIMemorySettings.PersonalMemoryKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => Policy);

        EffectiveResolver = new AIEffectiveMemoryResolver(_settings.Object, Preference);
        Service = new AIMemoryService(Repository, _resolvers, EffectiveResolver, Mock.Of<IEventAggregator>());

        _backOfficeSecurity.Setup(s => s.CurrentUser).Returns(() => SignedIn is { } key ? User(key) : null);
        _security.Setup(s => s.BackOfficeSecurity).Returns(_backOfficeSecurity.Object);

        _users.Setup(u => u.GetAsync(It.IsAny<IEnumerable<Guid>>()))
            .ReturnsAsync((IEnumerable<Guid> keys) => keys.Where(k => k != DeletedUserKey).Select(User).ToList());

        _agents.Setup(a => a.GetAgentsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => _agentList.ToList());
        _agents.Setup(a => a.GetAgentAsync(It.IsAny<Guid>(), true, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, bool _, CancellationToken _) => _agentList.FirstOrDefault(a => a.Id == id));
    }

    public FakeAIMemoryRepository Repository { get; } = new();

    public FakePersonalSwitch Preference { get; } = new();

    public AIEffectiveMemoryResolver EffectiveResolver { get; }

    public AIMemoryService Service { get; }

    /// <summary>The signed-in user. <c>null</c> for nobody.</summary>
    public Guid? SignedIn { get; set; } = Guid.NewGuid();

    public Guid UserKey => SignedIn!.Value;

    public bool SiteEnabled { get; set; } = true;

    public AIPersonalMemoryPolicy Policy { get; set; } = AIPersonalMemoryPolicy.Allowed;

    /// <summary>A creator key the user service no longer knows.</summary>
    public Guid DeletedUserKey { get; } = Guid.NewGuid();

    public AIMemorySpace AboutYou => new(AIMemorySpaceTypes.User, UserKey);

    public AIMemorySpace PrivateSpace(AIAgent agent) => new(AIMemorySpaceTypes.UserAgent, UserKey, agent.Id);

    public AIAgent AddAgent(string name, AIAgentMemoryMode mode = AIAgentMemoryMode.WorkAndPerson)
    {
        var agent = new AIAgent(Guid.NewGuid())
        {
            Alias = name.ToLowerInvariant(),
            Name = name,
            Config = new AIStandardAgentConfig { MemoryMode = mode }
        };
        _agentList.Add(agent);
        return agent;
    }

    /// <summary>Adds a check after the rules, as the Decision check does.</summary>
    public void AddSaveCheck(IAIMemorySaveCheck check) => _saveChecks.Add(check);

    public MineMemoryController Mine() => new(_security.Object, _mapper, _users.Object, _resolvers, Service, _agents.Object, _settings.Object);

    public UpdateMinePreferencesMemoryController Preferences() => new(_security.Object, _mapper, _users.Object, _resolvers, Service);

    public SpaceMemoryController Space() => new(_security.Object, _mapper, _users.Object, _resolvers, Service);

    public ByIdMemoryController ById() => new(_security.Object, _mapper, _users.Object, _resolvers, Service);

    public UpdateMemoryController Update() => new(_security.Object, _mapper, _users.Object, _resolvers, Service, new AIMemorySaveCheckCollection(() => _saveChecks));

    public MoveMemoryController Move() => new(_security.Object, _mapper, _users.Object, _resolvers, Service, _agents.Object);

    public KeepMemoryController Keep() => new(_security.Object, _mapper, _users.Object, _resolvers, Service);

    public RestoreMemoryController Restore() => new(_security.Object, _mapper, _users.Object, _resolvers, Service);

    public DeleteMemoryController Delete() => new(_security.Object, _mapper, _users.Object, _resolvers, Service);

    private static IUser User(Guid key)
    {
        var user = new Mock<IUser>();
        user.Setup(u => u.Key).Returns(key);
        user.Setup(u => u.Name).Returns($"User {key.ToString()[..4]}");
        return user.Object;
    }
}

/// <summary>
/// The personal switch in memory: <c>null</c> until a user sets it, like <see cref="AIMemoryUserPreference"/>.
/// </summary>
internal sealed class FakePersonalSwitch : IAIMemoryUserPreference
{
    private readonly Dictionary<Guid, bool> _values = [];

    public Task<bool?> GetAboutYouEnabledAsync(Guid userKey, CancellationToken cancellationToken = default)
        => Task.FromResult<bool?>(_values.TryGetValue(userKey, out var value) ? value : null);

    public Task<Attempt<UserDataOperationStatus>> SetAboutYouEnabledAsync(Guid userKey, bool enabled, CancellationToken cancellationToken = default)
    {
        _values[userKey] = enabled;
        return Task.FromResult(Attempt.Succeed(UserDataOperationStatus.Success));
    }
}

/// <summary>
/// A save check that gives a fixed answer, standing in for the Decision check.
/// </summary>
internal sealed class FixedSaveCheck(AIMemorySaveCheckResult? answer) : IAIMemorySaveCheck
{
    public int Calls { get; private set; }

    public Task<AIMemorySaveCheckResult?> CheckSaveAsync(AIMemorySaveCheckContext context, CancellationToken cancellationToken = default)
    {
        Calls++;
        return Task.FromResult(answer);
    }
}
