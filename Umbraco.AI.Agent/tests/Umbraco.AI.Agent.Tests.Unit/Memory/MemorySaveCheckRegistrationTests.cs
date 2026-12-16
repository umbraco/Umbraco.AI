#pragma warning disable UMBRACOAI_DECISION // Tests the experimental Decision capability

using Microsoft.Extensions.DependencyInjection;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Configuration;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// The full AddUmbracoAIAgentCore pipeline can't run outside a CMS host (TypeLoader), so this runs the
// real default registration through the builder's own RegisterWith, as Umbraco's composer does.
public class MemorySaveCheckRegistrationTests
{
    public class GivenTheDefaultRegistration
    {
        private readonly AIMemorySaveCheckCollection _collection;

        public GivenTheDefaultRegistration()
        {
            var builder = new AIMemorySaveCheckCollectionBuilder();
            UmbracoBuilderExtensions.AddDefaultAIMemorySaveChecks(builder);

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(new Mock<IAIDecisionService>().Object);
            services.AddSingleton(new Mock<IAIProfileService>().Object);
            services.AddSingleton(new Mock<IAIExperimentalFeatures>().Object);
            builder.RegisterWith(services);

            _collection = services.BuildServiceProvider().GetRequiredService<AIMemorySaveCheckCollection>();
        }

        [Fact]
        public void TheRulesCheckIsFirstThenDecision()
            => _collection.Select(c => c.GetType()).ShouldBe([typeof(AIMemoryRulesCheck), typeof(DecisionMemorySaveCheck)]);

        [Fact]
        public async Task ASecretIsNotSaved()
        {
            var result = await _collection.CheckSaveAsync(
                MemorySaveCheckTestHelpers.Context("key sk-" + new string('c', 40)));

            result.Outcome.ShouldBe(AIMemorySaveCheckOutcome.NotSaved);
        }
    }
}
