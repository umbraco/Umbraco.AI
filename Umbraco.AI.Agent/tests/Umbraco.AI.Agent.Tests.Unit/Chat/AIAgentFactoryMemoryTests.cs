using System.Reflection;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Chat;
using Umbraco.AI.Agent.Core.Configuration;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Core.RuntimeContext;
using Umbraco.AI.Agent.Core.Surfaces;
using Umbraco.AI.Agent.Core.Workflows;
using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using MsAIAgent = Microsoft.Agents.AI.AIAgent;
using UmbracoAIAgent = Umbraco.AI.Agent.Core.Agents.AIAgent;

#pragma warning disable UMBRACOAI_DECISION // Tests the experimental Decision capability

namespace Umbraco.AI.Agent.Tests.Unit.Chat;

// MEM-04 AC1/AC2, MEM-08 AC6, MEM-17 AC3/AC11 reach a run through AIAgentFactory attaching the memory provider
// and through the registration helpers wiring its dependencies. Memory Off adds no provider at all.
public class AIAgentFactoryMemoryTests
{
    private static readonly Guid ProfileId = Guid.NewGuid();

    /// <summary>
    /// A memory provider factory over mocks, for tests that build an <see cref="AIAgentFactory"/> and don't care about memory.
    /// </summary>
    internal static AIMemoryContextProviderFactory MemoryFactory()
        => new(
            new Mock<IAIMemoryService>().Object,
            new AIMemorySpaceResolverCollection(() => []),
            new Mock<IAIEffectiveMemoryResolver>().Object,
            new AIMemorySaveCheckCollection(() => []),
            new Mock<IAIRuntimeContextAccessor>().Object,
            new Mock<IAIEntityContextHelper>().Object,
            new Mock<IBackOfficeSecurityAccessor>().Object);

    private static async Task<IReadOnlyList<AIContextProvider>> ProvidersAsync(AIAgentMemoryMode mode)
    {
        var profile = new AIProfile { Id = ProfileId, Alias = "p", Name = "P", ConnectionId = Guid.Empty };
        var profiles = new Mock<IAIProfileService>();
        profiles.Setup(x => x.GetProfileAsync(ProfileId, It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        var clients = new Mock<IAIChatClientFactory>();
        clients.Setup(x => x.CreateClientAsync(profile, It.IsAny<CancellationToken>())).ReturnsAsync(new Mock<IChatClient>().Object);

        var functions = new Mock<IAIFunctionFactory>();
        functions.Setup(f => f.Create(It.IsAny<IEnumerable<IAITool>>())).Returns([]);

        var factory = new AIAgentFactory(
            new Mock<IAIRuntimeContextScopeProvider>().Object,
            new AIRuntimeContextContributorCollection(() => []),
            profiles.Object,
            clients.Object,
            new AIToolCollection(() => []),
            new AIToolScopeCollection(() => []),
            functions.Object,
            new AIAgentWorkflowCollection(() => []),
            new AIAgentSurfaceCollection(() => []),
            MemoryFactory());

        var agent = new UmbracoAIAgent
        {
            Id = Guid.NewGuid(),
            Alias = "a",
            Name = "A",
            ProfileId = ProfileId,
            AgentType = AIAgentType.Standard,
            Config = new AIStandardAgentConfig { MemoryMode = mode },
        };

        var result = await factory.CreateAgentAsync(agent);

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var inner = (MsAIAgent)result.GetType().BaseType!.GetProperty("InnerAgent", flags)!.GetValue(result)!;
        return ((IEnumerable<AIContextProvider>?)inner.GetType().GetProperty("AIContextProviders", flags)!.GetValue(inner))?.ToList() ?? [];
    }

    public class GivenAnAgentWithMemoryOff
    {
        [Fact]
        public async Task NoMemoryProviderIsAttached() => (await ProvidersAsync(AIAgentMemoryMode.Off)).ShouldBeEmpty();
    }

    public class GivenAnAgentWithMemoryOn
    {
        [Theory]
        [InlineData(AIAgentMemoryMode.Work)]
        [InlineData(AIAgentMemoryMode.WorkAndPerson)]
        public async Task TheMemoryProviderIsAttached(AIAgentMemoryMode mode)
            => (await ProvidersAsync(mode)).ShouldHaveSingleItem().ShouldBeOfType<AIMemoryContextProvider>();
    }

    public class GivenTheDefaultRegistration
    {
        private readonly ServiceProvider _provider;

        public GivenTheDefaultRegistration()
        {
            // The full AddUmbracoAIAgentCore can't run outside a CMS host (TypeLoader), so this runs the real default
            // registrations through the builders' own RegisterWith, as Umbraco's composer does.
            var checks = new AIMemorySaveCheckCollectionBuilder();
            UmbracoBuilderExtensions.AddDefaultAIMemorySaveChecks(checks);
            var resolvers = new AIMemorySpaceResolverCollectionBuilder();
            UmbracoBuilderExtensions.AddDefaultAIMemorySpaceResolvers(resolvers);

            var services = new ServiceCollection();
            services.AddLogging();
            checks.RegisterWith(services);
            resolvers.RegisterWith(services);
            services.AddSingleton(new Mock<IAIDecisionService>().Object);
            services.AddSingleton(new Mock<IAIProfileService>().Object);
            services.AddSingleton(new Mock<IAIExperimentalFeatures>().Object);
            services.AddSingleton(new Mock<IAIMemoryRepository>().Object);
            services.AddSingleton(new Mock<IAISettingsService>().Object);
            services.AddSingleton(new Mock<IUserDataService>().Object);
            services.AddSingleton(new Mock<IEventAggregator>().Object);
            services.AddSingleton(new Mock<IAIRuntimeContextAccessor>().Object);
            services.AddSingleton(new Mock<IAIEntityContextHelper>().Object);
            services.AddSingleton(new Mock<IBackOfficeSecurityAccessor>().Object);
            UmbracoBuilderExtensions.AddAIMemoryServices(services);
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        }

        [Fact]
        public void TheProviderFactoryResolves()
            => _provider.GetRequiredService<AIMemoryContextProviderFactory>()
                .Create(Guid.NewGuid(), AIAgentMemoryMode.Work).ShouldNotBeNull();
    }
}
