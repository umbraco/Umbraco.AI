using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Agents;

/// <summary>
/// On upgrade to opt-in knowledge sets, agents that existed before the upgrade get every installed set, once.
/// </summary>
public class AIAgentKnowledgeSetSeedTests
{
    private static readonly DateTime Cutoff = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly Dictionary<string, string?> _keyValues = new();
    private readonly List<AIAgent> _agents = [];
    private readonly List<AIAgent> _saved = [];
    private readonly Mock<IKeyValueService> _keyValueService = new();
    private readonly Mock<IAIAgentUnrestrictedWriter> _writer = new();
    private RuntimeLevel _level = RuntimeLevel.Run;
    private ServerRole _role = ServerRole.Single;
    private bool _failReads;
    private string[] _installedSets = ["engage", "commerce"];

    public AIAgentKnowledgeSetSeedTests()
    {
        _keyValueService.Setup(x => x.GetValue(It.IsAny<string>()))
            .Returns((string key) => _keyValues.GetValueOrDefault(key));
        _keyValueService.Setup(x => x.SetValue(It.IsAny<string>(), It.IsAny<string>()))
            .Callback((string key, string value) => _keyValues[key] = value);
        _writer.Setup(x => x.SaveAgentUnrestrictedAsync(It.IsAny<AIAgent>(), It.IsAny<CancellationToken>()))
            .Callback((AIAgent a, CancellationToken _) => _saved.Add(a))
            .ReturnsAsync((AIAgent a, CancellationToken _) => a);
    }

    [Fact]
    public async Task Start_WithPendingSeed_GivesEmptyStandardAgentsFromBeforeTheUpgradeEverySet()
    {
        PendingSeed();
        var old = Standard(created: Cutoff.AddDays(-1));

        await StartAsync();

        _saved.ShouldHaveSingleItem().ShouldBe(old);
        ((AIStandardAgentConfig)old.Config!).KnowledgeSetIds.ShouldBe(["engage", "commerce"]);
        _keyValues[AIAgentKnowledgeSetSeedNotificationHandler.AgentStateKey].ShouldBe(AIAgentKnowledgeSetSeedNotificationHandler.Done);
    }

    [Fact]
    public async Task Start_WithPendingSeed_LeavesOtherAgentsAlone()
    {
        PendingSeed();
        Standard(created: Cutoff.AddMinutes(1)); // created after the upgrade
        Standard(created: Cutoff.AddDays(-1), knowledgeSetIds: ["forms"]); // already chose
        _agents.Add(new AIAgent
        {
            Alias = "orchestrated",
            Name = "Orchestrated",
            AgentType = AIAgentType.Orchestrated,
            Config = new AIOrchestratedAgentConfig(),
            DateCreated = Cutoff.AddDays(-1),
        });

        await StartAsync();

        _saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task SecondStart_ChangesNothing()
    {
        PendingSeed();
        Standard(created: Cutoff.AddDays(-1));
        await StartAsync();
        _saved.Clear();
        Standard(created: Cutoff.AddDays(-2));

        await StartAsync();

        _saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_WithNoSeedRecorded_ChangesNothing()
    {
        Standard(created: Cutoff.AddDays(-1));

        await StartAsync();

        _saved.ShouldBeEmpty();
        _keyValues.ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_WithNoKnowledgeSetsInstalled_SavesNothingAndFinishes()
    {
        PendingSeed();
        _installedSets = [];
        Standard(created: Cutoff.AddDays(-1));

        await StartAsync();

        _saved.ShouldBeEmpty();
        _keyValues[AIAgentKnowledgeSetSeedNotificationHandler.AgentStateKey].ShouldBe(AIAgentKnowledgeSetSeedNotificationHandler.Done);
    }

    [Theory]
    [InlineData(RuntimeLevel.Upgrade, ServerRole.Single)]
    [InlineData(RuntimeLevel.Run, ServerRole.Subscriber)]
    public async Task Start_BeforeTheSiteRunsOrOnASubscriber_Waits(RuntimeLevel level, ServerRole role)
    {
        PendingSeed();
        _level = level;
        _role = role;
        Standard(created: Cutoff.AddDays(-1));

        await StartAsync();

        _saved.ShouldBeEmpty();
        _keyValues[AIAgentKnowledgeSetSeedNotificationHandler.AgentStateKey].ShouldNotBe(AIAgentKnowledgeSetSeedNotificationHandler.Done);
    }

    [Fact]
    public async Task Start_WhenOneSaveFails_SeedsTheRestAndFinishes()
    {
        PendingSeed();
        var failing = Standard(created: Cutoff.AddDays(-2));
        var ok = Standard(created: Cutoff.AddDays(-1));
        _writer.Setup(x => x.SaveAgentUnrestrictedAsync(failing, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("invalid"));

        await Should.NotThrowAsync(StartAsync);

        _saved.ShouldHaveSingleItem().ShouldBe(ok);

        // Not retried: a retry would also refill items an admin has emptied on purpose since.
        _keyValues[AIAgentKnowledgeSetSeedNotificationHandler.AgentStateKey].ShouldBe(AIAgentKnowledgeSetSeedNotificationHandler.Done);
    }

    [Fact]
    public async Task Start_WhenReadingFails_KeepsTheSeedPendingForTheNextStart()
    {
        PendingSeed();
        _failReads = true;

        await Should.NotThrowAsync(StartAsync);

        _keyValues[AIAgentKnowledgeSetSeedNotificationHandler.AgentStateKey].ShouldNotBe(AIAgentKnowledgeSetSeedNotificationHandler.Done);
    }

    [Fact]
    public void RecordCutoff_DoesNotMoveAPendingCutoffOrRestartAFinishedSeed()
    {
        var first = AIAgentKnowledgeSetSeedNotificationHandler.RecordCutoff(_keyValueService.Object, Cutoff);
        var again = AIAgentKnowledgeSetSeedNotificationHandler.RecordCutoff(_keyValueService.Object, Cutoff.AddDays(1));
        _keyValues[AIAgentKnowledgeSetSeedNotificationHandler.AgentStateKey] = AIAgentKnowledgeSetSeedNotificationHandler.Done;
        AIAgentKnowledgeSetSeedNotificationHandler.RecordCutoff(_keyValueService.Object, Cutoff.AddDays(2));

        first.ShouldBe(Cutoff);
        again.ShouldBe(Cutoff);
        _keyValues[AIAgentKnowledgeSetSeedNotificationHandler.AgentStateKey].ShouldBe(AIAgentKnowledgeSetSeedNotificationHandler.Done);
    }

    private void PendingSeed()
        => AIAgentKnowledgeSetSeedNotificationHandler.RecordCutoff(_keyValueService.Object, Cutoff);

    private AIAgent Standard(DateTime created, IReadOnlyList<string>? knowledgeSetIds = null)
    {
        var agent = new AIAgent
        {
            Alias = $"agent-{_agents.Count}",
            Name = "Agent",
            AgentType = AIAgentType.Standard,
            Config = new AIStandardAgentConfig { KnowledgeSetIds = knowledgeSetIds ?? [] },
            DateCreated = created,
        };
        _agents.Add(agent);
        return agent;
    }

    private Task StartAsync()
    {
        var runtimeState = Mock.Of<IRuntimeState>(x => x.Level == _level);
        var roles = Mock.Of<IServerRoleAccessor>(x => x.CurrentServerRole == _role);
        var reader = new Mock<IAIAgentUnrestrictedReader>();
        reader.Setup(x => x.GetAgentsUnrestrictedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _failReads ? throw new InvalidOperationException("db down") : _agents.ToList());
        var sets = new AIKnowledgeSetCollection(() => _installedSets
            .Select(id => Mock.Of<IAIKnowledgeSet>(s => s.Id == id && s.Name == id))
            .ToList());

        var handler = new AIAgentKnowledgeSetSeedNotificationHandler(
            runtimeState,
            roles,
            _keyValueService.Object,
            sets,
            reader.Object,
            _writer.Object,
            NullLogger<AIAgentKnowledgeSetSeedNotificationHandler>.Instance);

        return handler.HandleAsync(new UmbracoApplicationStartedNotification(false), CancellationToken.None);
    }
}
