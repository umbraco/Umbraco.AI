// MEM-20 — Builders choose per agent (AC1-AC3); MEM-19 — agents use it (AC7, AC8, AC14 agent half, AC15-AC17)
using System.Runtime.CompilerServices;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Chat;
using Umbraco.AI.Agent.Core.Configuration;
using Umbraco.AI.Agent.Core.Context;
using Umbraco.AI.Agent.Core.InlineAgents;
using Umbraco.AI.Agent.Web.Api.Management.Agent.Mapping;
using Umbraco.AI.Agent.Web.Api.Management.Agent.Models;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Settings;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Core.Web;

using Xunit;

using CoreConstants = Umbraco.AI.Core.Constants;
using UmbracoAIAgent = Umbraco.AI.Agent.Core.Agents.AIAgent;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// AC1-AC3: AIStandardAgentConfig, the serializer and AgentMapDefinition (as in AgentMemoryModeTests).
// AC7, AC8, AC15, AC16: a real ScopedAIAgent run, reading ContextKeys.IncludePersonalContext from the runtime
// context the chat client sees. The flag is set whatever the site memory switch says: the site personal-context
// switch is PersonalContextResolver's to honour (PersonalContextResolverTests), the memory switch is not read here.
// AC17: the real resolver registration (see also Context/AgentContextResolverOrderTests). AC4 (the toggle) is checked
// by T37's live acceptance: the Agent client has no component tests.
public class AgentPersonalContextTests
{
    private static UmbracoMapper CreateMapper()
        => new(
            new MapDefinitionCollection(() => new IMapDefinition[] { new AgentMapDefinition(Mock.Of<IShortStringHelper>()) }),
            TestCoreScopeProvider.Create(),
            NullLogger<UmbracoMapper>.Instance);

    // Runs the agent once and returns the flag the chat client saw in the runtime context (null when absent).
    private static async Task<bool?> RunAndReadFlagAsync(UmbracoAIAgent definition)
    {
        var scopeProvider = new AIRuntimeContextScopeProvider();
        var probe = new FlagProbeChatClient(scopeProvider);
        var agent = new ScopedAIAgent(
            new ChatClientAgent(probe, new ChatClientAgentOptions { Name = definition.Alias }),
            definition,
            [],
            [],
            null,
            scopeProvider,
            new AIRuntimeContextContributorCollection(() => []));

        await foreach (var _ in agent.RunStreamingAsync([new ChatMessage(ChatRole.User, "hi")]))
        {
        }

        return probe.Seen;
    }

    private sealed class FlagProbeChatClient(IAIRuntimeContextAccessor accessor) : IChatClient
    {
        public bool? Seen { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            Seen = accessor.Context?.GetValue<bool?>(CoreConstants.ContextKeys.IncludePersonalContext);
            yield return new ChatResponseUpdate(ChatRole.Assistant, "ok");
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    #region Happy path

    public class GivenANewAgent
    {
        private readonly AIStandardAgentConfig _config;
        private readonly StandardAgentConfigModel _createdThroughTheApi;

        public GivenANewAgent()
        {
            _config = new AIStandardAgentConfig();
            var agent = CreateMapper().Map<UmbracoAIAgent>(new CreateAgentRequestModel
            {
                Alias = "test-agent",
                Name = "Test Agent",
                AgentType = "standard",
                Config = new StandardAgentConfigModel()
            })!;
            agent.Id = Guid.NewGuid();
            _createdThroughTheApi = (StandardAgentConfigModel)CreateMapper().Map<AgentResponseModel>(agent)!.Config!;
        }

        // AC1
        [Fact]
        public void IncludePersonalContext_IsTrue()
        {
            _config.IncludePersonalContext.ShouldBeTrue();
        }

        // AC1: saved through the create mapping without the field
        [Fact]
        public void SavedWithoutTheField_ReadsTrueFromTheApi()
        {
            _createdThroughTheApi.IncludePersonalContext.ShouldBeTrue();
        }
    }

    public class GivenStoredConfigWithoutTheField
    {
        private readonly AIStandardAgentConfig _config = (AIStandardAgentConfig)AIAgentConfigSerializer.Deserialize(
            AIAgentType.Standard, "{\"instructions\":\"hi\"}")!;

        // AC2
        [Fact]
        public void IncludePersonalContext_ReadsTrue()
        {
            _config.IncludePersonalContext.ShouldBeTrue();
        }
    }

    public class GivenAnAgentWithItTurnedOff
    {
        private readonly AgentResponseModel _response;
        private readonly UmbracoAIAgent _agent;

        public GivenAnAgentWithItTurnedOff()
        {
            var mapper = CreateMapper();
            _agent = mapper.Map<UmbracoAIAgent>(new CreateAgentRequestModel
            {
                Alias = "test-agent",
                Name = "Test Agent",
                AgentType = "standard",
                Config = new StandardAgentConfigModel { IncludePersonalContext = false }
            })!;
            _agent.Id = Guid.NewGuid();
            _response = mapper.Map<AgentResponseModel>(_agent)!;
        }

        // AC3
        [Fact]
        public void Config_HasFalse()
        {
            ((StandardAgentConfigModel)_response.Config!).IncludePersonalContext.ShouldBeFalse();
        }

        // AC3: the value survives the JSON the config is stored as
        [Fact]
        public void StoredConfig_ReadsBackAsFalse()
        {
            var json = AIAgentConfigSerializer.Serialize(_agent.Config);
            var config = (AIStandardAgentConfig)AIAgentConfigSerializer.Deserialize(AIAgentType.Standard, json)!;

            config.IncludePersonalContext.ShouldBeFalse();
        }
    }

    public class GivenTheSiteMemorySwitchOff
    {
        // AC7: Agent.Memory.Enabled = false is not read by the run; the flag follows the agent's setting alone
        [Fact]
        public async Task Run_SetsTheFlag()
        {
            var flag = await RunAndReadFlagAsync(new UmbracoAIAgent
            {
                Alias = "a",
                Name = "a",
                Config = new AIStandardAgentConfig { IncludePersonalContext = true, MemoryMode = AIAgentMemoryMode.Off }
            });

            flag.ShouldBe(true);
        }
    }

    public class GivenAnInlineAgentWhoseBuilderTurnsPersonalContextOn
    {
        // AC16
        [Fact]
        public async Task Run_SetsTheFlag()
        {
            var agent = new AIInlineAgentBuilder().WithAlias("inline-agent").WithPersonalContext().Build();

            (await RunAndReadFlagAsync(agent)).ShouldBe(true);
        }
    }

    public class GivenAnAgentWithAnAIContextAndAUserWithAnAlwaysResource
    {
        private readonly Type[] _order;

        public GivenAnAgentWithAnAIContextAndAUserWithAnAlwaysResource()
        {
            var builder = new AIContextResolverCollectionBuilder();
            builder.Append<ProfileContextResolver>()
                .Append<ContentContextResolver>()
                .Append<KnowledgeSetContextResolver>()
                .Append<PersonalContextResolver>()
                .Append<AdditionalResourcesContextResolver>();
            UmbracoBuilderExtensions.AddAgentContextResolver(builder);

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(new Mock<IAIRuntimeContextAccessor>().Object);
            services.AddSingleton(new Mock<IAIContextService>().Object);
            services.AddSingleton(new Mock<IAIProfileService>().Object);
            services.AddSingleton(new Mock<IUmbracoContextFactory>().Object);
            services.AddSingleton(new Mock<IAIPersonalContextService>().Object);
            services.AddSingleton(new Mock<IAISettingsService>().Object);
            services.AddSingleton(new Mock<IAIAgentUnrestrictedReader>().Object);
            services.AddSingleton(new AIKnowledgeSetCollection(() => []));
            builder.RegisterWith(services);

            _order = services.BuildServiceProvider().GetRequiredService<AIContextResolverCollection>()
                .Select(r => r.GetType()).ToArray();
        }

        // AC17: the agent's AI Context resolves before the personal context, which resolves before the memory block
        [Fact]
        public void Chat_AgentContextComesBeforeThePersonalResource()
        {
            var order = _order.ToList();

            order.IndexOf(typeof(AgentContextResolver)).ShouldBeLessThan(order.IndexOf(typeof(PersonalContextResolver)));
            order.IndexOf(typeof(PersonalContextResolver)).ShouldBeLessThan(order.IndexOf(typeof(AdditionalResourcesContextResolver)));
        }
    }

    #endregion

    #region Sad path

    public class GivenAnAgentWithItOff
    {
        // AC8
        [Fact]
        public async Task Run_DoesNotSetTheFlag()
        {
            var flag = await RunAndReadFlagAsync(new UmbracoAIAgent
            {
                Alias = "a",
                Name = "a",
                Config = new AIStandardAgentConfig { IncludePersonalContext = false }
            });

            flag.ShouldNotBe(true);
        }
    }

    public class GivenAnAgentTestRunWithIncludePersonalContextOn
    {
        // AC14
        // The personal context resolver returns nothing when UnattendedRun is set (PersonalContextResolverTests);
        // the test feature sets it on the run, so the resource never reaches the system prompt
        [Fact]
        public async Task TestRun_IsMarkedUnattended()
        {
            var run = await Agents.AgentTestUnattendedRunTests.AgentTestRun.ExecuteAsync();

            run.Options!.AdditionalProperties![CoreConstants.ContextKeys.UnattendedRun].ShouldBe(true);
        }
    }

    public class GivenAnInlineAgentBuiltWithoutTouchingTheSetting
    {
        // AC15
        [Fact]
        public async Task Run_DoesNotSetTheFlag()
        {
            var agent = new AIInlineAgentBuilder().WithAlias("inline-agent").Build();

            (await RunAndReadFlagAsync(agent)).ShouldNotBe(true);
        }
    }

    #endregion
}
