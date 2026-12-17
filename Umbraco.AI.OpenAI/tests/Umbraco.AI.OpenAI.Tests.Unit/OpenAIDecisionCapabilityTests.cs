// DEC-7 — OpenAI as a Decision provider (AC1).
//
// Drives a real OpenAIProvider and its Decision capability through IAICapability.GetModelsAsync, the
// call behind the profile editor's model list. The account's model list is seeded into the provider's
// IMemoryCache under the key OpenAIProvider.GetCacheKey builds, which GetAvailableModelIdsAsync reads
// first, so no HTTP call is made.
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

using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Memory;

using OpenAI;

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
                OpenAIProvider.GetCacheKey(Settings),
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

    // A mixed batch is one decision call: M.E.AI's OpenAI adapter sends every question in one request.
    public class GivenAMixedBatchOfThreeQuestions
    {
        private const string Answers =
            """
            {"answers":[
              {"type":"predicate","name":"spam","probability":0.1},
              {"type":"choice","choice":"a","confidence":0.8,"name":"topic","probabilities":[{"probability":0.9,"value":"a"},{"probability":0.1,"value":"b"}]},
              {"type":"score","confidence":0.6,"name":"quality","probabilities":[{"label":"0","probability":0.4,"value":0},{"label":"1","probability":0.6,"value":1}],"score":0.6}
            ],"model":"gpt-6-luna","usage":{"input_tokens":10,"output_tokens":0,"total_tokens":10}}
            """;

        private readonly CountingHandler _handler = new();
        private readonly DecisionResponse _response;

        public GivenAMixedBatchOfThreeQuestions()
        {
            var client = new OpenAIClient(
                    new ApiKeyCredential("test-key"),
                    new OpenAIClientOptions
                    {
                        Transport = new HttpClientPipelineTransport(new HttpClient(_handler)),
                        RetryPolicy = new ClientRetryPolicy(0),
                    })
                .GetDecisionsClient()
                .AsIDecisionClient("gpt-6-luna");

            _response = client.GetDecisionAsync(new DecisionRequest(
                [
                    new BinaryDecisionQuestion("spam", "Is it spam?"),
                    new ChoiceDecisionQuestion("topic", [new DecisionCandidate("a", "A"), new DecisionCandidate("b", "B")], "Which topic?"),
                    new ScoreDecisionQuestion("quality", [new DecisionScoreLevel("0", "Low"), new DecisionScoreLevel("1", "High")], "How good?"),
                ]) { State = System.Text.Json.JsonSerializer.SerializeToElement("An article") }).GetAwaiter().GetResult();
        }

        [Fact]
        public void MakesOneHttpCall() => _handler.Calls.ShouldBe(1);

        [Fact]
        public void AnswersAllThreeQuestions() => _response.Answers.Count.ShouldBe(3);

        private sealed class CountingHandler : HttpMessageHandler
        {
            public int Calls { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Calls++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Answers, System.Text.Encoding.UTF8, "application/json"),
                });
            }
        }
    }

    #endregion
}
