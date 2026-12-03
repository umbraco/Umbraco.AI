// MEM-22 — Memory and personal context settings move with Deploy (AC5, AC6, AC11, AC12)
using System;
using System.Text.Json;
using System.Text.Json.Nodes;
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
using Umbraco.Deploy.Infrastructure.Serialization;

using Xunit;

namespace Umbraco.AI.Agent.Deploy.Tests.Unit.Connectors.ServiceConnectors;

// Real entry point: UmbracoAIAgentServiceConnector's export and import. The connector has no memory
// dependency at all, so a memory can't reach the export: the export spec checks that by its JSON.
public class AgentMemoryDeployTests
{
    private static async Task<AIAgentArtifact> ExportAsync(AIAgent agent)
        => (await Connector(Mock.Of<IAIAgentUnrestrictedWriter>()).GetArtifactAsync(Udi(), agent))!;

    private static async Task<AIStandardAgentConfig> ImportAsync(AIAgentArtifact artifact)
    {
        AIAgent? saved = null;
        var writer = new Mock<IAIAgentUnrestrictedWriter>();
        writer.Setup(x => x.SaveAgentUnrestrictedAsync(It.IsAny<AIAgent>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIAgent a, CancellationToken _) => saved = a);
        var connector = Connector(writer.Object);
        var state = new ArtifactDeployState<AIAgentArtifact, AIAgent>(artifact, null, connector, 3);
        await connector.ProcessAsync(state, Mock.Of<IDeployContext>(), 3);
        return (AIStandardAgentConfig)saved!.Config!;
    }

    private static UmbracoAIAgentServiceConnector Connector(IAIAgentUnrestrictedWriter writer)
    {
        var settings = new Mock<UmbracoAIDeploySettingsAccessor>(MockBehavior.Strict, null!);
        settings.Setup(x => x.Settings).Returns(new UmbracoAIDeploySettings());
        return new UmbracoAIAgentServiceConnector(
            new Mock<IAIProfileService>().Object,
            settings.Object,
            new Mock<IUserGroupService>().Object,
            new Mock<IAIAgentUnrestrictedReader>().Object,
            writer);
    }

    private static AIAgent Agent(AIStandardAgentConfig config) => new()
    {
        Alias = "agent",
        Name = "Agent",
        AgentType = AIAgentType.Standard,
        Config = config,
    };

    private static GuidUdi Udi() => new(UmbracoAIAgentConstants.UdiEntityType.Agent, Guid.NewGuid());

    private static AIAgentArtifact ArtifactWithConfig(string? configJson)
        => new(Udi()) { Alias = "agent", Name = "Agent", AgentType = "Standard", Config = configJson };

    #region Happy path

    public class GivenAnAgentWithMemoryModeWorkAndPerson
    {
        // AC5
        [Fact]
        public async Task RoundTrip_KeepsMemoryModeWorkAndPerson()
        {
            var artifact = await ExportAsync(Agent(new AIStandardAgentConfig { MemoryMode = AIAgentMemoryMode.WorkAndPerson }));

            (await ImportAsync(artifact)).MemoryMode.ShouldBe(AIAgentMemoryMode.WorkAndPerson);
        }

        [Fact]
        public async Task Export_WritesTheModeByCamelCaseName_NotANumber()
        {
            var artifact = await ExportAsync(Agent(new AIStandardAgentConfig { MemoryMode = AIAgentMemoryMode.WorkAndPerson }));

            JsonNode.Parse(artifact.Config!)!["memoryMode"]!.GetValue<string>().ShouldBe("workAndPerson");
        }

        [Fact]
        public async Task WholeArtifact_ThroughDeploysSerializer_KeepsBothSettings()
        {
            var exported = await ExportAsync(Agent(new AIStandardAgentConfig
            {
                MemoryMode = AIAgentMemoryMode.WorkAndPerson,
                IncludePersonalContext = false,
            }));

            // Deploy registers the type at startup; a unit test has to do it itself.
            UdiParser.RegisterUdiType(UmbracoAIAgentConstants.UdiEntityType.Agent, UdiType.GuidUdi);

            var json = ArtifactJsonConvert.SerializeObject(exported);
            var roundTripped = (AIAgentArtifact)ArtifactJsonConvert.DeserializeObject(json)!;
            var imported = await ImportAsync(roundTripped);

            imported.MemoryMode.ShouldBe(AIAgentMemoryMode.WorkAndPerson);
            imported.IncludePersonalContext.ShouldBeFalse();
        }
    }

    public class GivenAnAgentWithIncludePersonalContextOff
    {
        // AC6
        [Fact]
        public async Task RoundTrip_KeepsIncludePersonalContextFalse()
        {
            var artifact = await ExportAsync(Agent(new AIStandardAgentConfig { IncludePersonalContext = false }));

            (await ImportAsync(artifact)).IncludePersonalContext.ShouldBeFalse();
        }
    }

    #endregion

    #region Sad path

    public class GivenAnOlderAgentArtifact
    {
        // AC11
        [Fact]
        public async Task Import_ReadsIncludePersonalContextAsTrue()
        {
            var imported = await ImportAsync(ArtifactWithConfig("""{"allowedToolIds":[]}"""));

            imported.IncludePersonalContext.ShouldBeTrue();
        }

        [Fact]
        public async Task Import_ReadsMemoryModeAsOff()
        {
            var imported = await ImportAsync(ArtifactWithConfig("""{"allowedToolIds":[]}"""));

            imported.MemoryMode.ShouldBe(AIAgentMemoryMode.Off);
        }
    }

    public class GivenAMemoryModeThisVersionDoesNotKnow
    {
        [Theory]
        [InlineData("\"telepathy\"")]
        [InlineData("99")]
        [InlineData("-1")]
        [InlineData("null")]
        [InlineData("{}")]
        public async Task Import_DoesNotThrow_AndReadsOff(string value)
        {
            var imported = await ImportAsync(ArtifactWithConfig($$"""{"memoryMode":{{value}}}"""));

            imported.MemoryMode.ShouldBe(AIAgentMemoryMode.Off);
        }

        [Theory]
        [InlineData("2")]
        [InlineData("\"WorkAndPerson\"")]
        [InlineData("\"workAndPerson\"")]
        public async Task Import_ReadsAKnownNumberOrName(string value)
        {
            var imported = await ImportAsync(ArtifactWithConfig($$"""{"memoryMode":{{value}}}"""));

            imported.MemoryMode.ShouldBe(AIAgentMemoryMode.WorkAndPerson);
        }
    }

    public class GivenAnAgentWithMemories
    {
        // AC12
        [Fact]
        public async Task Export_HoldsNoMemoryText()
        {
            // The connector takes no memory store, so "Prefers British spelling" has nowhere to come from.
            var artifact = await ExportAsync(Agent(new AIStandardAgentConfig { MemoryMode = AIAgentMemoryMode.WorkAndPerson }));

            var json = JsonSerializer.Serialize(artifact);
            json.ShouldNotContain("Prefers British spelling");
            JsonNode.Parse(artifact.Config!)!.AsObject().Select(p => p.Key).Where(k => k.Contains("emor", StringComparison.OrdinalIgnoreCase))
                .ShouldBe(["memoryMode"]);
        }
    }

    #endregion
}
