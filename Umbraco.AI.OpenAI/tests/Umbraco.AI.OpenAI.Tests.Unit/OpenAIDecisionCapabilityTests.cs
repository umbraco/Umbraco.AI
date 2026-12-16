// DEC-7 — OpenAI as a Decision provider (AC1).
//
// Drives a real OpenAIProvider and its Decision capability through IAICapability.GetModelsAsync, the
// call behind the profile editor's model list. The account's model list is seeded into the provider's
// IMemoryCache under the key OpenAIProvider.GetAvailableModelIdsAsync reads first, so no HTTP call is
// made; that key format is the one private detail this spec leans on.
//
// AC2-AC4 depend on what a real OpenAI decision model answers (kinds and batch, an image judged as
// mostly red, a refusal mapped by M.E.AI's OpenAIDecisionClient to UnansweredDecisionAnswer), so they
// are checked against the live API, not faked here.
//
// The capability is OpenAIDecisionCapability, registered by
// OpenAIProvider's constructor.
#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI decision types are experimental
#pragma warning disable OPENAI001 // OpenAI decisions client is experimental

using Microsoft.Extensions.Caching.Memory;

using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.OpenAI.Tests.Unit.Fakes;

namespace Umbraco.AI.OpenAI.Tests.Unit;

public class OpenAIDecisionCapabilityTests
{
    #region Happy path

    // AC1
    public class GivenAnAccountWithGpt6LunaWhenCreatingADecisionProfile
    {
        private static readonly OpenAIProviderSettings Settings = new() { ApiKey = "test-key" };

        private readonly IReadOnlyList<AIModelDescriptor> _models;

        public GivenAnAccountWithGpt6LunaWhenCreatingADecisionProfile()
        {
            var cache = new MemoryCache(new MemoryCacheOptions());
            cache.Set(
                $"OpenAI_Models_{Settings.ApiKey!.GetHashCode()}:{Settings.Endpoint ?? "default"}",
                (IReadOnlyList<string>)["gpt-4o", "gpt-6-luna", "text-embedding-3-small", "whisper-1"]);

            var provider = new OpenAIProvider(new FakeProviderInfrastructure(), cache);
            var decision = provider.GetCapabilities().Single(c => c.Kind == AICapability.Decision);

            _models = decision.GetModelsAsync(Settings).GetAwaiter().GetResult();
        }

        [Fact]
        public void OffersGpt6Luna() => _models.Select(m => m.Model.ModelId).ShouldContain("gpt-6-luna");

        [Fact]
        public void OffersNoChatOnlyModels() => _models.Select(m => m.Model.ModelId).ShouldNotContain("gpt-4o");
    }

    #endregion
}
