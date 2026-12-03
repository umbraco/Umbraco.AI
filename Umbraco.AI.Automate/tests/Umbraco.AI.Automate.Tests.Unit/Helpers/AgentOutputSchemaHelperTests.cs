using System.Text.Json;

using Json.Schema;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Templates;
using Umbraco.AI.Automate.Actions;
using Umbraco.AI.Automate.Helpers;

using Xunit;

using AIAgent = Umbraco.AI.Agent.Core.Agents.AIAgent;

namespace Umbraco.AI.Automate.Tests.Unit.Helpers;

public class AgentOutputSchemaHelperTests
{
    private readonly Mock<IAIAgentUnrestrictedReader> _agentServiceMock = new();
    private static readonly Guid TestAgentId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task GetOutputSchemaAsync_WithNoStructuredOutput_ReturnsRawResponseSchema()
    {
        // Arrange
        var agent = new AIAgent { Alias = "a", Name = "A", Config = new AIStandardAgentConfig() };
        _agentServiceMock
            .Setup(s => s.GetAgentUnrestrictedAsync(TestAgentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(agent);

        // Act
        var schema = await AgentOutputSchemaHelper.GetOutputSchemaAsync(_agentServiceMock.Object, TestAgentId);

        // Assert
        var properties = PropertyNames(schema);
        properties.ShouldContain(RunAgentAction.RawResponseKey);
    }

    [Fact]
    public async Task GetOutputSchemaAsync_WithStructuredOutput_IncludesRawResponseAlongsideStructuredProperties()
    {
        // Arrange
        var outputSchema = JsonSerializer.Deserialize<JsonElement>(
            """{"type":"object","properties":{"summary":{"type":"string"},"score":{"type":"integer"}}}""");

        var agent = new AIAgent
        {
            Alias = "a",
            Name = "A",
            Config = new AIStandardAgentConfig { OutputSchema = outputSchema },
        };

        _agentServiceMock
            .Setup(s => s.GetAgentUnrestrictedAsync(TestAgentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(agent);

        // Act
        var schema = await AgentOutputSchemaHelper.GetOutputSchemaAsync(_agentServiceMock.Object, TestAgentId);

        // Assert
        var properties = PropertyNames(schema);
        properties.ShouldContain("summary");
        properties.ShouldContain("score");
        properties.ShouldContain(RunAgentAction.RawResponseKey);
    }

    [Fact]
    public async Task GetOutputSchemaAsync_LinkedAgent_UsesTheTemplatesOutputSchema()
    {
        // Arrange
        var templateSchema = JsonSerializer.Deserialize<JsonElement>(
            """{"type":"object","properties":{"seoScore":{"type":"integer"}}}""");
        var template = new Mock<IAIAgentTemplate>();
        template.SetupGet(t => t.Id).Returns("seo-reviewer");
        template.SetupGet(t => t.OutputSchema).Returns(templateSchema);
        template.SetupGet(t => t.ToolIds).Returns([]);
        template.SetupGet(t => t.ToolScopeIds).Returns([]);
        template.SetupGet(t => t.KnowledgeSetIds).Returns([]);
        var templates = new AIAgentTemplateCollection(() => [template.Object]);

        var agent = new AIAgent
        {
            Alias = "a",
            Name = "A",
            TemplateId = "seo-reviewer",
            Config = new AIStandardAgentConfig(),
        };

        _agentServiceMock
            .Setup(s => s.GetAgentUnrestrictedAsync(TestAgentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(agent);

        // Act
        var schema = await AgentOutputSchemaHelper.GetOutputSchemaAsync(_agentServiceMock.Object, TestAgentId, templates);

        // Assert
        var properties = PropertyNames(schema);
        properties.ShouldContain("seoScore");
        properties.ShouldContain(RunAgentAction.RawResponseKey);
    }

    private static IReadOnlyCollection<string> PropertyNames(JsonSchema schema)
    {
        var properties = schema.GetProperties();
        properties.ShouldNotBeNull();
        return properties!.Keys.ToList();
    }
}
