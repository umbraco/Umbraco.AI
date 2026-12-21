#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DR-14 — Ask several questions in one call from C# (AC1, AC3, AC6-AC10).

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

/// <summary>
/// Through the real <see cref="Umbraco.AI.Core.Decision.AIDecisionService"/> + factory pipeline
/// (see <see cref="DecisionPipelineHarness"/>); only the provider client is faked.
/// </summary>
public class DecisionBatchTests
{
    private static DecisionRequest MixedRequest() => new(
    [
        new BinaryDecisionQuestion("refund", "Does the customer want a refund?", "Wants a refund", "Does not want a refund"),
        new ChoiceDecisionQuestion(
            "category",
            [new DecisionCandidate("refund", "Refund"), new DecisionCandidate("rebooking", "Rebooking")],
            "What is the request about?"),
        new ScoreDecisionQuestion(
            "mood",
            [new DecisionScoreLevel("0", "Calm"), new DecisionScoreLevel("1", "Concerned"), new DecisionScoreLevel("2", "Angry")],
            "How frustrated is the customer?"),
    ])
    {
        State = JsonSerializer.SerializeToElement("My flight was cancelled. I'm furious. Can I get my money back?"),
    };

    private static readonly BinaryDecisionAnswer RefundAnswer = new("refund", 0.97);

    private static readonly ChoiceDecisionAnswer CategoryAnswer = new(
        "category",
        "refund",
        [new DecisionProbability("refund", 0.82), new DecisionProbability("rebooking", 0.18)]);

    private static readonly ScoreDecisionAnswer MoodAnswer = new(
        "mood",
        1.3,
        [new DecisionProbability("0", 0.0), new DecisionProbability("1", 0.7), new DecisionProbability("2", 0.3)]);

    private static DecisionResponse AllAnswered() => new([RefundAnswer, CategoryAnswer, MoodAnswer]) { ModelId = "jev-1.13.0" };

    private static Task<DecisionResponse> AskAsync(DecisionPipelineHarness harness, DecisionRequest request)
        => harness.Service.GetDecisionAsync(b => b.WithAlias("batch").WithProfile(DecisionPipelineHarness.ProfileAlias), request);

    #region Happy path

    public class GivenAMixedThreeQuestionRequest
    {
        private readonly DecisionResponse _response;

        public GivenAMixedThreeQuestionRequest()
        {
            var harness = new DecisionPipelineHarness(new FakeDecisionClient(_ => AllAnswered()));
            _response = AskAsync(harness, MixedRequest()).GetAwaiter().GetResult();
        }

        [Fact]
        public void ReturnsAnswersInQuestionOrder()
            => _response.Answers.Select(a => a.QuestionId).ShouldBe(["refund", "category", "mood"]);

        [Fact]
        public void AnswersTheBinaryQuestionWithABinaryAnswer()
            => _response.GetAnswer("refund").ShouldBeOfType<BinaryDecisionAnswer>();

        [Fact]
        public void AnswersTheChoiceQuestionWithAChoiceAnswer()
            => _response.GetAnswer("category").ShouldBeOfType<ChoiceDecisionAnswer>();

        [Fact]
        public void AnswersTheScoreQuestionWithAScoreAnswer()
            => _response.GetAnswer("mood").ShouldBeOfType<ScoreDecisionAnswer>();

        [Fact]
        public void CarriesTheModelIdForTheWholeCall() => _response.ModelId.ShouldBe("jev-1.13.0");
    }

    public class GivenAMixedRequestSentOnce
    {
        [Fact]
        public async Task MakesOneProviderCall()
        {
            var client = new FakeDecisionClient(_ => AllAnswered());
            var harness = new DecisionPipelineHarness(client);

            await AskAsync(harness, MixedRequest());

            client.ReceivedRequests.Count.ShouldBe(1);
        }
    }

    public class GivenAProfileAlias
    {
        [Fact]
        public async Task ResolvesThatProfile()
        {
            var harness = new DecisionPipelineHarness(new FakeDecisionClient(_ => AllAnswered()));

            await AskAsync(harness, MixedRequest());

            harness.ProfileServiceMock.Verify(
                x => x.GetProfileByAliasAsync(DecisionPipelineHarness.ProfileAlias, It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }

    #endregion

    #region Sad path

    public class GivenAProviderThatSkipsAQuestion
    {
        [Fact]
        public async Task ThrowsAIProviderException()
        {
            var harness = new DecisionPipelineHarness(new FakeDecisionClient(_ => new DecisionResponse([RefundAnswer, CategoryAnswer])));

            await Should.ThrowAsync<AIProviderException>(() => AskAsync(harness, MixedRequest()));
        }
    }

    public class GivenAProviderThatAnswersAnUnaskedId
    {
        [Fact]
        public async Task ThrowsAIProviderException()
        {
            var harness = new DecisionPipelineHarness(new FakeDecisionClient(_ => new DecisionResponse(
            [
                RefundAnswer,
                CategoryAnswer,
                MoodAnswer,
                new BinaryDecisionAnswer("extra", 0.5),
            ])));

            await Should.ThrowAsync<AIProviderException>(() => AskAsync(harness, MixedRequest()));
        }
    }

    #endregion
}
