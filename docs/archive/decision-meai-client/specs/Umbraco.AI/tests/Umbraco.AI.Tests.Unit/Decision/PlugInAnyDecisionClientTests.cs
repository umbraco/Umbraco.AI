#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DEC-8 — Plug in any M.E.AI decision client (AC1-AC2).
//
// The "third-party" client is a plain IDecisionClient defined here, not FakeDecisionClient, so the specs
// prove nothing of ours is needed between a capability and an M.E.AI client.
//
// AC1 runs through the real AIDecisionService + factory pipeline (DecisionPipelineHarness, whose own
// capability is a thin AIDecisionCapabilityBase<FakeProviderSettings> that returns the client it was
// given). AC2 runs through a capability's public IAIDecisionCapability.CreateClientAsync with capability
// settings, which is what the factory calls for a profile that has them.
//
// ASSUMPTIONS (T2 builder confirms/adjusts): AIDecisionCapabilityBase<TSettings>.CreateClient returns
// IDecisionClient; AIDecisionCapabilityBase<TSettings, TCapabilitySettings>.ApplyCapabilitySettings takes
// (TCapabilitySettings, string? modelId, DecisionOptions); IAIDecisionCapability.CreateClientAsync returns
// IDecisionClient.

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

public class PlugInAnyDecisionClientTests
{
    private static DecisionRequest OneBinary() => new([new BinaryDecisionQuestion("spam", "Is this spam?", "Clearly spam", "Clearly genuine")])
    {
        State = JsonSerializer.SerializeToElement("Buy cheap pills now"),
    };

    /// <summary>Stands in for a client from another library: implements M.E.AI's interface directly.</summary>
    private sealed class ThirdPartyDecisionClient : IDecisionClient
    {
        public BinaryDecisionAnswer Answer { get; } = new("spam", 0.77);

        public DecisionOptions? ReceivedOptions { get; private set; }

        public Task<DecisionResponse> GetDecisionAsync(DecisionRequest request, DecisionOptions? options = null, CancellationToken cancellationToken = default)
        {
            ReceivedOptions = options;
            return Task.FromResult(new DecisionResponse([Answer]));
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => serviceType.IsInstanceOfType(this) ? this : null;

        public void Dispose()
        {
        }
    }

    private sealed class PinnedModelSettings
    {
        public string? ModelId { get; set; }
    }

    private sealed class PinningDecisionCapability(IAIProvider provider, IDecisionClient inner)
        : AIDecisionCapabilityBase<FakeProviderSettings, PinnedModelSettings>(provider)
    {
        protected override Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
            FakeProviderSettings settings,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AIModelDescriptor>>([]);

        protected override IDecisionClient CreateClient(FakeProviderSettings settings, string? modelId) => inner;

        protected override void ApplyCapabilitySettings(PinnedModelSettings capabilitySettings, string? modelId, DecisionOptions options)
            => options.ModelId = capabilitySettings.ModelId;
    }

    #region Happy path

    // AC1
    public class GivenAThinCapabilityReturningAThirdPartyClient
    {
        private readonly ThirdPartyDecisionClient _client = new();
        private readonly DecisionResponse _response;

        public GivenAThinCapabilityReturningAThirdPartyClient()
            => _response = new DecisionPipelineHarness(_client).Service
                .GetDecisionAsync(b => b.WithAlias("dec-8-thin"), OneBinary())
                .GetAwaiter().GetResult();

        [Fact(Skip = "Pending")]
        public void ReturnsThatClientsAnswers() => _response.Answers.Single().ShouldBeSameAs(_client.Answer);
    }

    // AC2
    public class GivenCapabilitySettingsThatSetTheModelId
    {
        private readonly ThirdPartyDecisionClient _client = new();

        public GivenCapabilitySettingsThatSetTheModelId()
        {
            IAIDecisionCapability capability = new PinningDecisionCapability(new FakeAIProvider("fake-provider", "Fake Provider"), _client);
            var client = capability.CreateClientAsync(
                    new FakeProviderSettings { ApiKey = "test-key" },
                    new PinnedModelSettings { ModelId = "pinned-model" },
                    "profile-model",
                    CancellationToken.None)
                .GetAwaiter().GetResult();

            client.GetDecisionAsync(OneBinary()).GetAwaiter().GetResult();
        }

        [Fact(Skip = "Pending")]
        public void TheThirdPartyClientReceivesThatModelId() => _client.ReceivedOptions!.ModelId.ShouldBe("pinned-model");
    }

    #endregion
}
