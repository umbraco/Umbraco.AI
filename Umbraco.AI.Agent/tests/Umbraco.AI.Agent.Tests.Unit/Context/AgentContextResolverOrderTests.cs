using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Configuration;
using Umbraco.AI.Agent.Core.Context;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Settings;
using Umbraco.Cms.Core.Web;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Context;

// The memory block is an additional resource, so the agent's AI Context must resolve before it. The five core
// resolvers are appended in Core's order (Core's registration is inline in its composer and can't run outside a
// CMS host), then the real Agent registration helper adds the agent resolver.
public class AgentContextResolverOrderTests
{
    public class GivenTheDefaultRegistration
    {
        private readonly Type[] _order;

        public GivenTheDefaultRegistration()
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

        [Fact]
        public void AgentContextResolvesBeforeAdditionalResources()
            => _order.ToList().IndexOf(typeof(AgentContextResolver))
                .ShouldBeLessThan(_order.ToList().IndexOf(typeof(AdditionalResourcesContextResolver)));

        [Fact]
        public void AgentContextResolvesBeforePersonalContext()
            => _order.ToList().IndexOf(typeof(AgentContextResolver))
                .ShouldBeLessThan(_order.ToList().IndexOf(typeof(PersonalContextResolver)));

        [Fact]
        public void AgentContextResolvesAfterKnowledgeSets()
            => _order.ToList().IndexOf(typeof(AgentContextResolver))
                .ShouldBeGreaterThan(_order.ToList().IndexOf(typeof(KnowledgeSetContextResolver)));
    }
}
