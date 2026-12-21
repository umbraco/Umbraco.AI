// MEM-04 (AC14) and MEM-19 (AC14, agent half): an agent test run is marked unattended, so the memory provider and the
// personal context resolver (both honour Constants.ContextKeys.UnattendedRun, see their own tests) load nothing.

using System.Runtime.CompilerServices;
using System.Text.Json;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.Agent.Core.Tests;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Models;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Tests;

using Xunit;

using CoreConstants = Umbraco.AI.Core.Constants;

namespace Umbraco.AI.Agent.Tests.Unit.Agents;

public class AgentTestUnattendedRunTests
{
    public class GivenAnAgentTestRun
    {
        private readonly AgentTestRun _run = AgentTestRun.ExecuteAsync().GetAwaiter().GetResult();

        // MEM-04 AC14, MEM-19 AC14: the options the agent run starts with carry the marker
        [Fact]
        public void Run_IsMarkedUnattended()
            => _run.Options!.AdditionalProperties![CoreConstants.ContextKeys.UnattendedRun].ShouldBe(true);

        // The transcript's system message preview is built without the runner's personal context too
        [Fact]
        public void SystemMessagePreview_IsBuiltInAnUnattendedScope()
            => _run.ScopeWasUnattendedWhenContributorsRan.ShouldBeTrue();
    }

    public sealed class AgentTestRun
    {
        public AIAgentExecutionOptions? Options { get; private set; }

        public bool ScopeWasUnattendedWhenContributorsRan { get; private set; }

        public static async Task<AgentTestRun> ExecuteAsync()
        {
            var run = new AgentTestRun();
            var agentId = Guid.NewGuid();

            var agentService = new Mock<IAIAgentService>();
            agentService
                .Setup(x => x.StreamAgentAGUIAsync(agentId, It.IsAny<AGUIRunRequest>(), null, It.IsAny<AIAgentExecutionOptions>(), It.IsAny<CancellationToken>()))
                .Callback<Guid, AGUIRunRequest, IEnumerable<AIFrontendTool>?, AIAgentExecutionOptions, CancellationToken>((_, _, _, options, _) => run.Options = options)
                .Returns(NoEvents());

            var modelResolver = new Mock<IAIEditableModelResolver>();
            modelResolver
                .Setup(x => x.ResolveModel(typeof(AgentTestFeatureConfig), It.IsAny<object?>(), It.IsAny<AIEditableModelSchema?>()))
                .Returns(new AgentTestFeatureConfig { Message = "Hello" });
            var infrastructure = new Mock<IAITestFeatureInfrastructure>();
            infrastructure.SetupGet(x => x.ContextResolver).Returns(new AITestContextResolver());
            infrastructure.SetupGet(x => x.SchemaBuilder).Returns(Mock.Of<IAIEditableModelSchemaBuilder>());
            infrastructure.SetupGet(x => x.ModelResolver).Returns(modelResolver.Object);

            var context = new AIRuntimeContext([]);
            var scope = new Mock<IAIRuntimeContextScope>();
            scope.SetupGet(x => x.Context).Returns(context);
            var scopeProvider = new Mock<IAIRuntimeContextScopeProvider>();
            scopeProvider.Setup(x => x.CreateScope(It.IsAny<IEnumerable<AIRequestContextItem>>())).Returns(scope.Object);

            var contextConverter = new Mock<IAGUIContextConverter>();
            contextConverter
                .Setup(x => x.ConvertToRequestContextItems(It.IsAny<IEnumerable<AGUIContextItem>?>()))
                .Returns([]);

            var contributor = new Mock<IAIRuntimeContextContributor>();
            contributor
                .Setup(x => x.Contribute(context))
                .Callback<AIRuntimeContext>(c => run.ScopeWasUnattendedWhenContributorsRan = c.GetValue<bool>(CoreConstants.ContextKeys.UnattendedRun));

            var feature = new AgentTestFeature(
                agentService.Object,
                contextConverter.Object,
                scopeProvider.Object,
                new AIRuntimeContextContributorCollection(() => [contributor.Object]),
                infrastructure.Object);

            var test = new AITest
            {
                Alias = "agent-test",
                Name = "Agent test",
                TestFeatureId = "agent",
                TestTargetId = agentId,
                TestFeatureConfig = JsonSerializer.SerializeToElement(new { message = "Hello" }),
            };

            await feature.ExecuteAsync(test, 1, null, null, null, CancellationToken.None);
            return run;
        }

        private static async IAsyncEnumerable<IAGUIEvent> NoEvents([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }
}
