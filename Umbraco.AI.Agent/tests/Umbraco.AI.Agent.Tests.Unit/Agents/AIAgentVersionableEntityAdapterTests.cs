using Moq;
using Shouldly;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Core.Versioning;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Agents;

public class AIAgentVersionableEntityAdapterTests
{
    private readonly IAIVersionableEntityAdapter _adapter = new AIAgentVersionableEntityAdapter(
        Mock.Of<IAIAgentService>(),
        Mock.Of<IAIEntityVersionService>());

    [Fact]
    public void SnapshotRoundTrip_PreservesGuardrailIdsAndScope()
    {
        var agent = new AIAgent
        {
            Alias = "probe",
            Name = "Probe",
            ProfileId = Guid.NewGuid(),
            GuardrailIds = [Guid.NewGuid(), Guid.NewGuid()],
            Scope = new AIAgentScope
            {
                AllowRules = [new AIAgentScopeRule { Sections = ["content"], EntityTypes = ["document"] }]
            },
            Config = new AIStandardAgentConfig()
        };

        var json = _adapter.CreateSnapshot(agent);
        var restored = (AIAgent)_adapter.RestoreFromSnapshot(json)!;

        restored.GuardrailIds.ShouldBe(agent.GuardrailIds);
        restored.Scope.ShouldNotBeNull();
        restored.Scope!.AllowRules.Count.ShouldBe(1);
        restored.Scope.AllowRules[0].Sections.ShouldBe(new[] { "content" });
        restored.Scope.AllowRules[0].EntityTypes.ShouldBe(new[] { "document" });
    }

    [Fact]
    public void SnapshotRoundTrip_WithNoGuardrailsOrScope_RestoresEmptyAndNull()
    {
        var agent = new AIAgent
        {
            Alias = "probe",
            Name = "Probe",
            ProfileId = Guid.NewGuid(),
            Config = new AIStandardAgentConfig()
        };

        var json = _adapter.CreateSnapshot(agent);
        var restored = (AIAgent)_adapter.RestoreFromSnapshot(json)!;

        restored.GuardrailIds.ShouldBeEmpty();
        restored.Scope.ShouldBeNull();
    }

    [Fact]
    public void SnapshotRoundTrip_PreservesOrchestratedAgentTypeAndConfig()
    {
        var agent = new AIAgent
        {
            Alias = "probe",
            Name = "Probe",
            ProfileId = Guid.NewGuid(),
            AgentType = AIAgentType.Orchestrated,
            Config = new AIOrchestratedAgentConfig { WorkflowId = "wf-1" }
        };

        var json = _adapter.CreateSnapshot(agent);

        // AgentType is serialized as a string (JsonStringEnumConverter is registered globally).
        json.ShouldContain("\"agentType\":\"Orchestrated\"");

        var restored = (AIAgent)_adapter.RestoreFromSnapshot(json)!;

        restored.AgentType.ShouldBe(AIAgentType.Orchestrated);
        var config = restored.Config.ShouldBeOfType<AIOrchestratedAgentConfig>();
        config.WorkflowId.ShouldBe("wf-1");
    }

    [Fact]
    public void CompareVersions_ReportsGuardrailAndScopeChanges()
    {
        var guardrailId = Guid.NewGuid();
        var from = new AIAgent
        {
            Alias = "probe",
            Name = "Probe",
            ProfileId = Guid.NewGuid(),
            Config = new AIStandardAgentConfig()
        };
        var to = new AIAgent
        {
            Alias = "probe",
            Name = "Probe",
            ProfileId = from.ProfileId,
            GuardrailIds = [guardrailId],
            Scope = new AIAgentScope { AllowRules = [new AIAgentScopeRule { Sections = ["content"] }] },
            Config = new AIStandardAgentConfig()
        };

        var changes = _adapter.CompareVersions(from, to);

        changes.ShouldContain(c => c.Path == "GuardrailIds");
        changes.ShouldContain(c => c.Path == "Scope");
    }

    [Fact]
    public void SnapshotAndRestore_RoundTripsStarterPrompts()
    {
        // Arrange
        var agent = CreateAgent(
        [
            new AIStarterPrompt { Prompt = "First starter" },
            new AIStarterPrompt { Prompt = "Second starter" },
        ]);

        // Act
        var snapshotJson = _adapter.CreateSnapshot(agent);
        var restored = (AIAgent?)_adapter.RestoreFromSnapshot(snapshotJson);

        // Assert
        restored.ShouldNotBeNull();
        restored.StarterPrompts.Select(p => p.Prompt).ShouldBe(["First starter", "Second starter"]);
    }

    [Fact]
    public void SnapshotAndRestore_WithNoStarterPrompts_RestoresEmptyList()
    {
        // Arrange
        var agent = CreateAgent([]);

        // Act
        var snapshotJson = _adapter.CreateSnapshot(agent);
        var restored = (AIAgent?)_adapter.RestoreFromSnapshot(snapshotJson);

        // Assert
        restored.ShouldNotBeNull();
        restored.StarterPrompts.ShouldBeEmpty();
    }

    [Fact]
    public void CompareVersions_WithChangedStarterPrompts_ReportsAChange()
    {
        // Arrange
        var from = CreateAgent([new AIStarterPrompt { Prompt = "Old starter" }]);
        var to = CreateAgent([new AIStarterPrompt { Prompt = "New starter" }]);

        // Act
        var changes = _adapter.CompareVersions(from, to);

        // Assert
        changes.ShouldContain(c => c.Path == "StarterPrompts");
    }

    [Fact]
    public void CompareVersions_WithIdenticalStarterPrompts_ReportsNoStarterPromptsChange()
    {
        // Arrange
        var from = CreateAgent([new AIStarterPrompt { Prompt = "Same starter" }]);
        var to = CreateAgent([new AIStarterPrompt { Prompt = "Same starter" }]);

        // Act
        var changes = _adapter.CompareVersions(from, to);

        // Assert
        changes.ShouldNotContain(c => c.Path == "StarterPrompts");
    }

    [Fact]
    public void CompareVersions_WithReorderedStarterPrompts_ReportsAChange()
    {
        // Arrange — reordering is itself an authored change
        var from = CreateAgent(
        [
            new AIStarterPrompt { Prompt = "A" },
            new AIStarterPrompt { Prompt = "B" },
        ]);
        var to = CreateAgent(
        [
            new AIStarterPrompt { Prompt = "B" },
            new AIStarterPrompt { Prompt = "A" },
        ]);

        // Act
        var changes = _adapter.CompareVersions(from, to);

        // Assert
        changes.ShouldContain(c => c.Path == "StarterPrompts");
    }

    [Fact]
    public void CompareVersions_WithConfigChanges_ReportsEachChangedSetting()
    {
        var from = CreateAgent([]);
        from.Config = new AIStandardAgentConfig { KnowledgeSetIds = ["engage"], Instructions = "Be brief" };
        var to = CreateAgent([]);
        to.ProfileId = from.ProfileId;
        to.Config = new AIStandardAgentConfig
        {
            KnowledgeSetIds = ["engage", "commerce"],
            Instructions = "Be brief",
            AllowedToolIds = ["content-get"],
        };

        var changes = _adapter.CompareVersions(from, to);

        changes.Select(c => c.Path).ShouldBe(["Config.knowledgeSetIds", "Config.allowedToolIds"], ignoreOrder: true);
        var knowledge = changes.Single(c => c.Path == "Config.knowledgeSetIds");
        knowledge.OldValue.ShouldBe("engage");
        knowledge.NewValue.ShouldBe("engage, commerce");
        changes.Single(c => c.Path == "Config.allowedToolIds").OldValue.ShouldBe("(none)");
    }

    [Fact]
    public void CompareVersions_WithIdenticalConfig_ReportsNoConfigChange()
    {
        var from = CreateAgent([]);
        from.Config = new AIStandardAgentConfig { KnowledgeSetIds = ["engage"], Instructions = "Be brief" };
        var to = CreateAgent([]);
        to.ProfileId = from.ProfileId;
        to.Config = new AIStandardAgentConfig { KnowledgeSetIds = ["engage"], Instructions = "Be brief" };

        _adapter.CompareVersions(from, to).ShouldBeEmpty();
    }

    private static AIAgent CreateAgent(IReadOnlyList<AIStarterPrompt> starterPrompts)
        => new()
        {
            Id = Guid.NewGuid(),
            Alias = "test-agent",
            Name = "Test Agent",
            AgentType = AIAgentType.Standard,
            ProfileId = Guid.NewGuid(),
            StarterPrompts = starterPrompts,
        };
}
