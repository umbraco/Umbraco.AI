using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Deploy.Artifacts;
using Umbraco.AI.Agent.Deploy.Connectors.ServiceConnectors;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Deploy.Configuration;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Deploy;
using Umbraco.Cms.Core.Services;

using Xunit;

namespace Umbraco.AI.Agent.Deploy.Tests.Unit.Connectors.ServiceConnectors;

public class UmbracoAIAgentServiceConnectorTests
{
    private readonly Mock<IAIAgentUnrestrictedWriter> _agentServiceMock;
    private readonly Mock<IAIAgentUnrestrictedReader> _agentReaderMock;
    private readonly Mock<IAIProfileService> _profileServiceMock;
    private readonly Mock<UmbracoAIDeploySettingsAccessor> _settingsAccessorMock;
    private readonly UmbracoAIAgentServiceConnector _connector;

    public UmbracoAIAgentServiceConnectorTests()
    {
        _agentServiceMock = new Mock<IAIAgentUnrestrictedWriter>();
        _agentReaderMock = new Mock<IAIAgentUnrestrictedReader>();
        _profileServiceMock = new Mock<IAIProfileService>();
        _settingsAccessorMock = new Mock<UmbracoAIDeploySettingsAccessor>(MockBehavior.Strict, null!);

        _settingsAccessorMock.Setup(x => x.Settings).Returns(new UmbracoAIDeploySettings());

        _connector = new UmbracoAIAgentServiceConnector(
            _profileServiceMock.Object,
            _settingsAccessorMock.Object,
            new Mock<IUserGroupService>().Object,
            _agentReaderMock.Object,
            _agentServiceMock.Object);
    }

    [Fact]
    public async Task GetEntityAsync_ReadsThroughTheUnrestrictedReader_SoALimitedAgentIsStillFound()
    {
        var limited = new AIAgent { Id = Guid.NewGuid(), Alias = "limited", Name = "Limited", AllowedUserGroupIds = [Guid.NewGuid()] };
        _agentReaderMock.Setup(x => x.GetAgentUnrestrictedAsync(limited.Id, It.IsAny<CancellationToken>())).ReturnsAsync(limited);

        var found = await _connector.GetEntityAsync(limited.Id);

        found.ShouldBeSameAs(limited);
    }

    [Fact]
    public async Task GetEntitiesAsync_ReadsThroughTheUnrestrictedReader_SoALimitedAgentIsStillExported()
    {
        var limited = new AIAgent { Id = Guid.NewGuid(), Alias = "limited", Name = "Limited", AllowedUserGroupIds = [Guid.NewGuid()] };
        _agentReaderMock.Setup(x => x.GetAgentsUnrestrictedAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { limited });

        var exported = await _connector.GetEntitiesAsync().ToListAsync();

        exported.ShouldBe([limited]);
    }

    [Fact]
    public async Task GetArtifactAsync_WithAllProperties_CreatesCompleteArtifact()
    {
        // Arrange
        var profileId = Guid.NewGuid();

        var agent = new AIAgent
        {
            Alias = "test-agent",
            Name = "Test Agent",
            Description = "Test description",
            AgentType = AIAgentType.Standard,
            ProfileId = profileId,
            Config = new AIStandardAgentConfig
            {
                ContextIds = [Guid.NewGuid()],
                Instructions = "Agent instructions",
                AllowedToolIds = ["search", "calculator"],
                AllowedToolScopeIds = ["content", "media"],
                UserGroupPermissions = new Dictionary<Guid, AIAgentUserGroupPermissions>
                {
                    { Guid.NewGuid(), new AIAgentUserGroupPermissions { AllowedToolIds = ["read", "write"] } },
                    { Guid.NewGuid(), new AIAgentUserGroupPermissions { AllowedToolIds = ["read"] } }
                },
            },
            SurfaceIds = ["backoffice", "frontend"],
            Scope = new AIAgentScope
            {
                AllowRules = [
                    new AIAgentScopeRule
                    {
                        Sections = ["content"],
                        EntityTypes = ["document"]
                    }
                ]
            },
            StarterPrompts = [new AIStarterPrompt { Prompt = "Summarize this page" }],
            IsActive = true
        };

        var udi = new GuidUdi("umbraco-ai-agent", agent.Id);

        // Act
        var artifact = await _connector.GetArtifactAsync(udi, agent);

        // Assert
        artifact.ShouldNotBeNull();
        artifact.Alias.ShouldBe("test-agent");
        artifact.Name.ShouldBe("Test Agent");
        artifact.Description.ShouldBe("Test description");
        artifact.AgentType.ShouldBe("Standard");
        artifact.IsActive.ShouldBeTrue();

        // Profile dependency
        artifact.ProfileUdi.ShouldNotBeNull();
        artifact.ProfileUdi.Guid.ShouldBe(profileId);
        artifact.Dependencies.ShouldContain(d =>
            d.Udi.EntityType == "umbraco-ai-profile" &&
            ((GuidUdi)d.Udi).Guid == profileId);

        // Arrays
        artifact.SurfaceIds.ShouldBe(new[] { "backoffice", "frontend" });

        // Starter prompts
        artifact.StarterPrompts.Select(p => p.Prompt).ShouldBe(["Summarize this page"]);

        // JSON properties
        artifact.Scope.ShouldNotBeNull();
        var scope = JsonSerializer.Deserialize<Dictionary<string, object>>(artifact.Scope.Value);
        scope.ShouldNotBeNull();
        scope.ShouldContainKey("AllowRules");

        // Config should be serialized as JSON
        artifact.Config.ShouldNotBeNull();
        var config = JsonSerializer.Deserialize<JsonElement>(artifact.Config);
        config.TryGetProperty("instructions", out var instructions).ShouldBeTrue();
        instructions.GetString().ShouldBe("Agent instructions");
    }

    [Fact]
    public async Task GetArtifactAsync_WithStandardConfigContexts_AddsContextDependencies()
    {
        // Arrange
        var contextIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var agent = new AIAgent
        {
            Alias = "test-agent",
            Name = "Test Agent",
            AgentType = AIAgentType.Standard,
            Config = new AIStandardAgentConfig { ContextIds = contextIds },
        };

        var udi = new GuidUdi("umbraco-ai-agent", agent.Id);

        // Act
        var artifact = await _connector.GetArtifactAsync(udi, agent);

        // Assert
        artifact.ShouldNotBeNull();
        artifact.Dependencies
            .Where(d => d.Udi.EntityType == "umbraco-ai-context")
            .Select(d => ((GuidUdi)d.Udi).Guid)
            .ShouldBe(contextIds, ignoreOrder: true);
    }

    [Fact]
    public async Task GetArtifactAsync_WithoutOptionalProperties_CreatesMinimalArtifact()
    {
        // Arrange
        var agent = new AIAgent
        {
            Alias = "test-agent",
            Name = "Test Agent",
            AgentType = AIAgentType.Standard,
            ProfileId = null,
            Config = null,
            SurfaceIds = [],
            Scope = null,
            IsActive = false
        };

        var udi = new GuidUdi("umbraco-ai-agent", agent.Id);

        // Act
        var artifact = await _connector.GetArtifactAsync(udi, agent);

        // Assert
        artifact.ShouldNotBeNull();
        artifact.ProfileUdi.ShouldBeNull();
        artifact.Scope.ShouldBeNull();
        artifact.Config.ShouldBeNull();
        artifact.AgentType.ShouldBe("Standard");
        artifact.IsActive.ShouldBeFalse();

        // Should not have profile dependencies
        artifact.Dependencies.ShouldNotContain(d => d.Udi.EntityType == "umbraco-ai-profile");
    }

    [Fact]
    public async Task GetArtifactAsync_WithOrchestratedAgent_SerializesAgentType()
    {
        // Arrange
        var agent = new AIAgent
        {
            Alias = "test-orchestration",
            Name = "Test Orchestration",
            AgentType = AIAgentType.Orchestrated,
            ProfileId = null,
            Config = new AIOrchestratedAgentConfig(),
            SurfaceIds = ["backoffice"],
            IsActive = true
        };

        var udi = new GuidUdi("umbraco-ai-agent", agent.Id);

        // Act
        var artifact = await _connector.GetArtifactAsync(udi, agent);

        // Assert
        artifact.ShouldNotBeNull();
        artifact.AgentType.ShouldBe("Orchestrated");
        artifact.Config.ShouldNotBeNull();
    }

    [Fact]
    public async Task GetArtifactAsync_WithNullAgent_ReturnsNull()
    {
        // Arrange
        var udi = new GuidUdi("umbraco-ai-agent", Guid.NewGuid());

        // Act
        var artifact = await _connector.GetArtifactAsync(udi, null);

        // Assert
        artifact.ShouldBeNull();
    }

    [Fact]
    public async Task GetEntityAsync_ReturnsAgent()
    {
        // Arrange
        var agentId = Guid.NewGuid();
        var agent = new AIAgent
        {
            Alias = "test-agent",
            Name = "Test Agent",
            ProfileId = null
        };

        _agentReaderMock
            .Setup(x => x.GetAgentUnrestrictedAsync(agentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(agent);

        // Act
        var result = await _connector.GetEntityAsync(agentId);

        // Assert
        result.ShouldBe(agent);
    }

    [Fact]
    public void GetEntityName_ReturnsAgentName()
    {
        // Arrange
        var agent = new AIAgent
        {
            Alias = "test-agent",
            Name = "Test Agent",
            ProfileId = null
        };

        // Act
        var name = _connector.GetEntityName(agent);

        // Assert
        name.ShouldBe("Test Agent");
    }

    [Fact]
    public void UdiEntityType_ReturnsCorrectType()
    {
        // Assert
        _connector.UdiEntityType.ShouldBe("umbraco-ai-agent");
    }

    [Fact]
    public async Task ProcessAsync_WithKnowledgeSets_RoundTripsThem()
    {
        var agent = new AIAgent
        {
            Alias = "test-agent",
            Name = "Test Agent",
            AgentType = AIAgentType.Standard,
            Config = new AIStandardAgentConfig { KnowledgeSetIds = ["engage", "commerce"] },
        };

        var artifact = await _connector.GetArtifactAsync(new GuidUdi("umbraco-ai-agent", agent.Id), agent);
        artifact.ShouldNotBeNull();
        artifact.Dependencies.ShouldNotContain(d => d.Udi.EntityType.Contains("knowledge"));

        AIAgent? savedAgent = null;
        _agentServiceMock
            .Setup(x => x.SaveAgentUnrestrictedAsync(It.IsAny<AIAgent>(), It.IsAny<CancellationToken>()))
            .Callback<AIAgent, CancellationToken>((a, _) => savedAgent = a)
            .ReturnsAsync((AIAgent a, CancellationToken _) => a);

        await _connector.ProcessAsync(
            new ArtifactDeployState<AIAgentArtifact, AIAgent>(artifact, null, _connector, 3),
            Mock.Of<IDeployContext>(),
            3);

        savedAgent.ShouldNotBeNull();
        savedAgent.Config.ShouldBeOfType<AIStandardAgentConfig>().KnowledgeSetIds.ShouldBe(["engage", "commerce"]);
    }

    [Fact]
    public async Task ProcessAsync_WithStarterPrompts_RoundTripsThem()
    {
        // Arrange
        var agent = new AIAgent
        {
            Alias = "test-agent",
            Name = "Test Agent",
            AgentType = AIAgentType.Standard,
            Config = new AIStandardAgentConfig(),
            StarterPrompts =
            [
                new AIStarterPrompt { Prompt = "First starter" },
                new AIStarterPrompt { Prompt = "Second starter" }
            ],
            IsActive = true
        };

        var udi = new GuidUdi("umbraco-ai-agent", agent.Id);
        var artifact = await _connector.GetArtifactAsync(udi, agent);
        artifact.ShouldNotBeNull();

        AIAgent? savedAgent = null;
        _agentServiceMock
            .Setup(x => x.SaveAgentUnrestrictedAsync(It.IsAny<AIAgent>(), It.IsAny<CancellationToken>()))
            .Callback<AIAgent, CancellationToken>((a, _) => savedAgent = a)
            .ReturnsAsync((AIAgent a, CancellationToken _) => a);

        var state = new ArtifactDeployState<AIAgentArtifact, AIAgent>(artifact, null, _connector, 3);

        // Act
        await _connector.ProcessAsync(state, Mock.Of<IDeployContext>(), 3);

        // Assert
        savedAgent.ShouldNotBeNull();
        savedAgent.StarterPrompts.Select(p => p.Prompt).ShouldBe(["First starter", "Second starter"]);
    }

    [Fact]
    public async Task ProcessAsync_WithMoreThanFourStarterPromptsInArtifact_ClampsToFourRatherThanThrowing()
    {
        // Arrange — an artifact from another version line, or after a future cap change, must not
        // fail the whole transfer over a presentation rule
        var agent = new AIAgent
        {
            Alias = "test-agent",
            Name = "Test Agent",
            AgentType = AIAgentType.Standard,
            Config = new AIStandardAgentConfig(),
            IsActive = true
        };

        var udi = new GuidUdi("umbraco-ai-agent", agent.Id);
        var artifact = await _connector.GetArtifactAsync(udi, agent);
        artifact.ShouldNotBeNull();
        artifact.StarterPrompts = Enumerable.Range(1, 5)
            .Select(i => new AIStarterPrompt { Prompt = $"Starter {i}" })
            .ToList();

        AIAgent? savedAgent = null;
        _agentServiceMock
            .Setup(x => x.SaveAgentUnrestrictedAsync(It.IsAny<AIAgent>(), It.IsAny<CancellationToken>()))
            .Callback<AIAgent, CancellationToken>((a, _) => savedAgent = a)
            .ReturnsAsync((AIAgent a, CancellationToken _) => a);

        var state = new ArtifactDeployState<AIAgentArtifact, AIAgent>(artifact, null, _connector, 3);

        // Act
        await Should.NotThrowAsync(() => _connector.ProcessAsync(state, Mock.Of<IDeployContext>(), 3));

        // Assert
        savedAgent.ShouldNotBeNull();
        savedAgent.StarterPrompts.Count.ShouldBe(4);
        savedAgent.StarterPrompts.Select(p => p.Prompt).ShouldBe(["Starter 1", "Starter 2", "Starter 3", "Starter 4"]);
    }

    [Fact]
    public async Task ProcessAsync_WithOverLongStarterPromptInArtifact_TruncatesRatherThanThrowing()
    {
        // Arrange — the length cap is clamped for the same reason the count cap is: leaving it to
        // SaveAgentAsync's guard would throw and fail the whole transfer
        var agent = new AIAgent
        {
            Alias = "test-agent",
            Name = "Test Agent",
            AgentType = AIAgentType.Standard,
            Config = new AIStandardAgentConfig(),
            IsActive = true
        };

        var udi = new GuidUdi("umbraco-ai-agent", agent.Id);
        var artifact = await _connector.GetArtifactAsync(udi, agent);
        artifact.ShouldNotBeNull();
        artifact.StarterPrompts = [new AIStarterPrompt { Prompt = new string('a', 250) }];

        AIAgent? savedAgent = null;
        _agentServiceMock
            .Setup(x => x.SaveAgentUnrestrictedAsync(It.IsAny<AIAgent>(), It.IsAny<CancellationToken>()))
            .Callback<AIAgent, CancellationToken>((a, _) => savedAgent = a)
            .ReturnsAsync((AIAgent a, CancellationToken _) => a);

        var state = new ArtifactDeployState<AIAgentArtifact, AIAgent>(artifact, null, _connector, 3);

        // Act
        await Should.NotThrowAsync(() => _connector.ProcessAsync(state, Mock.Of<IDeployContext>(), 3));

        // Assert
        savedAgent.ShouldNotBeNull();
        savedAgent.StarterPrompts.Single().Prompt.Length.ShouldBe(200);
    }

    [Theory]
    [InlineData("umbraco-seo-specialist")]
    [InlineData(null)]
    public async Task ProcessAsync_WithTemplateLink_RoundTripsIt(string? templateId)
    {
        var agent = new AIAgent
        {
            Alias = "seo",
            Name = "SEO",
            AgentType = AIAgentType.Standard,
            Config = new AIStandardAgentConfig { Instructions = "Site extras" },
            TemplateId = templateId,
        };

        var artifact = await _connector.GetArtifactAsync(new GuidUdi("umbraco-ai-agent", agent.Id), agent);
        artifact.ShouldNotBeNull();
        artifact.TemplateId.ShouldBe(templateId);
        // Not a dependency: templates ship in code.
        artifact.Dependencies.ShouldBeEmpty();

        var savedAgent = await ImportAsync(artifact, existing: null);

        savedAgent.TemplateId.ShouldBe(templateId);
        // Only the site's own values travel; the template's aren't copied in.
        savedAgent.Config.ShouldBeOfType<AIStandardAgentConfig>().Instructions.ShouldBe("Site extras");
    }

    [Fact]
    public async Task ProcessAsync_OverAnExistingAgent_TakesTheSourcesTemplateLink()
    {
        var artifact = new AIAgentArtifact(new GuidUdi("umbraco-ai-agent", Guid.NewGuid()))
        {
            Alias = "seo",
            Name = "SEO",
            AgentType = "Standard",
            TemplateId = null,
        };
        var existing = new AIAgent(artifact.Udi.Guid)
        {
            Alias = "seo",
            Name = "SEO",
            AgentType = AIAgentType.Standard,
            TemplateId = "umbraco-seo-specialist",
        };

        var savedAgent = await ImportAsync(artifact, existing);

        // Detached on the source, so detached here too.
        savedAgent.TemplateId.ShouldBeNull();
    }

    [Fact]
    public async Task ProcessAsync_OldArtifactWithoutTemplateId_ImportsAsNotLinked()
    {
        // An artifact written before the property existed never sets it, so it keeps the default.
        var artifact = new AIAgentArtifact(new GuidUdi("umbraco-ai-agent", Guid.NewGuid()))
        {
            Alias = "seo",
            Name = "SEO",
            AgentType = "Standard",
        };

        var savedAgent = await ImportAsync(artifact, existing: null);

        savedAgent.TemplateId.ShouldBeNull();
    }

    private async Task<AIAgent> ImportAsync(AIAgentArtifact artifact, AIAgent? existing)
    {
        AIAgent? savedAgent = null;
        _agentServiceMock
            .Setup(x => x.SaveAgentUnrestrictedAsync(It.IsAny<AIAgent>(), It.IsAny<CancellationToken>()))
            .Callback<AIAgent, CancellationToken>((a, _) => savedAgent = a)
            .ReturnsAsync((AIAgent a, CancellationToken _) => a);

        await _connector.ProcessAsync(
            new ArtifactDeployState<AIAgentArtifact, AIAgent>(artifact, existing, _connector, 3),
            Mock.Of<IDeployContext>(),
            3);

        savedAgent.ShouldNotBeNull();
        return savedAgent;
    }
}
