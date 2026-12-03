using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Agents.Selection;
using Umbraco.AI.Agent.Core.Surfaces;
using Umbraco.AI.Agent.Core.Templates;
using Umbraco.AI.Agent.Tests.Unit.Templates;
using Umbraco.AI.Core.Security;
using Umbraco.AI.Core.Tools;
using Umbraco.Cms.Core.Events;

using Xunit;

using static Umbraco.AI.Agent.Tests.Unit.Agents.Selection.AgentSelectionTestBuilders;

using UmbracoAIAgent = Umbraco.AI.Agent.Core.Agents.AIAgent;

namespace Umbraco.AI.Agent.Tests.Unit.Agents.Selection;

/// <summary>
/// Automatic agent selection never picks an agent whose template isn't installed.
/// </summary>
public class AgentSelectionTemplateTests
{
    private static readonly AIAgentTemplateCollection Templates = new FakeAgentTemplate().AsCollection();

    [Fact]
    public async Task TheBestMatchWhoseTemplateIsNotInstalled_IsNotPicked()
    {
        var orphan = CreateAgent(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"), "orphan");
        orphan.TemplateId = "removed-template";
        var open = CreateAgent(Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002"), "open-agent");

        // The classifier names the orphaned agent as the best match.
        var (llmSelector, _) = CreateLLMSelector(orphan.Id.ToString());
        var service = CreateService([orphan, open], llmSelector);

        var result = await service.SelectAgentAsync(CreateInput());

        result.ShouldNotBeNull().Agent.ShouldBe(open);
    }

    [Fact]
    public async Task TheBestMatchLinkedToAnInstalledTemplate_IsPicked()
    {
        var linked = CreateAgent(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"), "linked");
        linked.TemplateId = FakeAgentTemplate.DefaultId;
        var open = CreateAgent(Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002"), "open-agent");

        var (llmSelector, _) = CreateLLMSelector(linked.Id.ToString());
        var service = CreateService([linked, open], llmSelector);

        var result = await service.SelectAgentAsync(CreateInput());

        result.ShouldNotBeNull().Agent.ShouldBe(linked);
    }

    private static IAIAgentSelectionService CreateService(
        IReadOnlyList<UmbracoAIAgent> allAgents,
        params IAIAgentSelector[] selectors)
    {
        var accessor = CreateBackOfficeSecurityAccessor([]);

        var repository = new Mock<IAIAgentRepository>();
        repository
            .Setup(x => x.GetBySurfaceAsync(SurfaceId, It.IsAny<IReadOnlyCollection<Guid>?>(), It.IsAny<IReadOnlyCollection<string>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(allAgents); // As if the query didn't filter: the surface rule must still leave the agent out.

        var agentService = new AIAgentService(
            repository.Object,
            null!, // IAIEntityVersionService
            null!, // IAIAgentFactory
            null!, // IAGUIStreamingService
            null!, // IAGUIContextConverter
            null!, // IAGUIMessageConverter
            new AIToolCollection(() => []),
            null!, // IAIProfileService
            null!, // IAIGuardrailService
            null!, // IAIContextService
            Mock.Of<IEventAggregator>(),
            new AIPermissionService(accessor),
            backOfficeSecurityAccessor: null,
            loggerFactory: null,
            templateCollection: Templates);

        return new AIAgentSelectionService(
            agentService,
            new AIAgentSurfaceCollection(() => [new TestSurface()]),
            new AIAgentScopeValidator(Templates),
            new AIAgentSelectorCollection(() => selectors),
            Mock.Of<IEventAggregator>(),
            NullLogger<AIAgentSelectionService>.Instance,
            accessor);
    }
}
