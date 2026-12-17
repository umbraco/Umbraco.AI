#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DEC-1 — Ask decisions with M.E.AI types (AC1-AC7).
//
// Every spec goes through the real AIDecisionService over the real AIDecisionClientFactory pipeline
// (DecisionPipelineHarness); only the provider client is faked.
//
// ASSUMPTIONS (T2 builder confirms/adjusts, see specs/README.md "Fake and harness changes"):
// - IAIDecisionService.GetDecisionAsync(Action<AIDecisionBuilder>, DecisionRequest, CancellationToken)
//   and CreateDecisionClientAsync(Action<AIDecisionBuilder>, CancellationToken) -> IDecisionClient.
// - FakeDecisionClient implements IDecisionClient, takes Func<DecisionRequest, DecisionResponse>, and
//   records ReceivedRequests as (DecisionRequest Request, DecisionOptions? Options).
// - DecisionPipelineHarness takes an IDecisionClient and gains optional profileAlias and
//   decisionEnabled parameters, plus CreatedForModelId (the model id the capability was asked for).

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

public class AskDecisionsWithMeaiTypesTests
{
    private static DecisionRequest OneBinary(string id = "spam") => new([new BinaryDecisionQuestion(id, "Is this spam?", "Clearly spam", "Clearly genuine")])
    {
        State = JsonSerializer.SerializeToElement("Buy cheap pills now"),
    };

    private static FakeDecisionClient AnsweringEveryBinary(double trueProbability = 0.9) => new(request =>
        new DecisionResponse(request.Questions.Select(q => (DecisionAnswer)new BinaryDecisionAnswer(q.Id, trueProbability)).ToList()));

    #region Happy path

    // AC1
    public class GivenADefaultDecisionProfileAndNoProfileNamed
    {
        private readonly DecisionPipelineHarness _harness = new(AnsweringEveryBinary());

        public GivenADefaultDecisionProfileAndNoProfileNamed()
            => _harness.Service.GetDecisionAsync(b => b.WithAlias("dec-1-default"), OneBinary()).GetAwaiter().GetResult();

        [Fact(Skip = "Pending")]
        public void ResolvesTheDefaultDecisionProfile()
            => _harness.ProfileServiceMock.Verify(
                x => x.GetDefaultProfileAsync(AICapability.Decision, It.IsAny<CancellationToken>()),
                Times.Once);

        [Fact(Skip = "Pending")]
        public void CreatesTheClientForTheDefaultProfilesModel()
            => _harness.CreatedForModelId.ShouldBe(DecisionPipelineHarness.ModelId);
    }

    // AC2
    public class GivenADecisionProfileWithAliasStrictJudge
    {
        private readonly DecisionPipelineHarness _harness = new(AnsweringEveryBinary(), profileAlias: "strict-judge");

        public GivenADecisionProfileWithAliasStrictJudge()
            => _harness.Service.GetDecisionAsync(b => b.WithAlias("dec-1-alias").WithProfile("strict-judge"), OneBinary())
                .GetAwaiter().GetResult();

        [Fact(Skip = "Pending")]
        public void ResolvesTheProfileByThatAlias()
            => _harness.ProfileServiceMock.Verify(
                x => x.GetProfileByAliasAsync("strict-judge", It.IsAny<CancellationToken>()),
                Times.Once);
    }

    // AC3
    public class GivenABinaryAChoiceAndAScoreQuestion
    {
        private readonly DecisionResponse _response;

        public GivenABinaryAChoiceAndAScoreQuestion()
        {
            var request = new DecisionRequest(
            [
                new BinaryDecisionQuestion("spam", "Is this spam?", "Clearly spam", "Clearly genuine"),
                new ChoiceDecisionQuestion("topic", [new DecisionCandidate("news", "News"), new DecisionCandidate("blog", "Blog")], "Which topic?"),
                new ScoreDecisionQuestion("quality", [new DecisionScoreLevel("low", "Low"), new DecisionScoreLevel("high", "High")], "How good?"),
            ])
            {
                State = JsonSerializer.SerializeToElement("Some article text"),
            };

            var harness = new DecisionPipelineHarness(new FakeDecisionClient(_ => new DecisionResponse(
            [
                new BinaryDecisionAnswer("spam", 0.1),
                new ChoiceDecisionAnswer("topic", "news", [new DecisionProbability("news", 0.7), new DecisionProbability("blog", 0.3)]),
                new ScoreDecisionAnswer("quality", 1, [new DecisionProbability("low", 0.2), new DecisionProbability("high", 0.8)]),
            ])));

            _response = harness.Service.GetDecisionAsync(b => b.WithAlias("dec-1-batch"), request).GetAwaiter().GetResult();
        }

        [Fact(Skip = "Pending")]
        public void ReturnsOneAnswerPerQuestionInQuestionOrder()
            => _response.Answers.Select(a => a.QuestionId).ShouldBe(["spam", "topic", "quality"]);
    }

    // AC4
    public class GivenAClientFromCreateDecisionClientAsyncAndATypedDefinition
    {
        private sealed class SpamVerdict
        {
            public double SpamProbability { get; set; }
        }

        private readonly DecisionResponse<SpamVerdict> _response;

        public GivenAClientFromCreateDecisionClientAsyncAndATypedDefinition()
        {
            var harness = new DecisionPipelineHarness(AnsweringEveryBinary(trueProbability: 0.83));
            var client = harness.Service.CreateDecisionClientAsync(b => b.WithAlias("dec-1-typed")).GetAwaiter().GetResult();
            var definition = DecisionDefinition<SpamVerdict>.Create(d => d.BinaryProbability(x => x.SpamProbability, "Is this spam?"));

            _response = client.GetDecisionAsync("Buy cheap pills now", definition).GetAwaiter().GetResult();
        }

        [Fact(Skip = "Pending")]
        public void FillsTheTypedResultFromTheAnswers()
            => _response.Result.SpamProbability.ShouldBe(0.83);
    }

    // AC5
    public class GivenABuilderWithDecisionOptionsNamingModelJevMini
    {
        private readonly FakeDecisionClient _client = AnsweringEveryBinary();

        public GivenABuilderWithDecisionOptionsNamingModelJevMini()
        {
            var harness = new DecisionPipelineHarness(_client);
            harness.Service.GetDecisionAsync(
                    b => b.WithAlias("dec-1-options").WithDecisionOptions(new DecisionOptions { ModelId = "jev-mini" }),
                    OneBinary())
                .GetAwaiter().GetResult();
        }

        [Fact(Skip = "Pending")]
        public void PassesTheModelIdToTheProvider()
            => _client.ReceivedRequests.Single().Options!.ModelId.ShouldBe("jev-mini");
    }

    #endregion

    #region Sad path

    // AC6
    public class GivenDecisionIsTurnedOff
    {
        private readonly DecisionPipelineHarness _harness = new(AnsweringEveryBinary(), decisionEnabled: false);

        private Task GetDecision() => _harness.Service.GetDecisionAsync(b => b.WithAlias("dec-1-off"), OneBinary());

        private Task CreateClient() => _harness.Service.CreateDecisionClientAsync(b => b.WithAlias("dec-1-off"));

        [Fact(Skip = "Pending")]
        public Task GetDecisionAsyncThrowsInvalidOperationException() => Should.ThrowAsync<InvalidOperationException>(GetDecision);

        [Fact(Skip = "Pending")]
        public async Task GetDecisionAsyncSaysDecisionIsTurnedOff()
            => (await Record.ExceptionAsync(GetDecision))!.Message.ShouldContain("turned off");

        [Fact(Skip = "Pending")]
        public Task CreateDecisionClientAsyncThrowsInvalidOperationException() => Should.ThrowAsync<InvalidOperationException>(CreateClient);

        [Fact(Skip = "Pending")]
        public async Task CreateDecisionClientAsyncSaysDecisionIsTurnedOff()
            => (await Record.ExceptionAsync(CreateClient))!.Message.ShouldContain("turned off");
    }

    // AC7
    public class GivenABuilderNamingAChatProfile
    {
        private readonly DecisionPipelineHarness _harness = new(AnsweringEveryBinary(), profileCapability: AICapability.Chat);

        private Task GetDecision() => _harness.Service.GetDecisionAsync(
            b => b.WithAlias("dec-1-chat").WithProfile(DecisionPipelineHarness.ProfileAlias),
            OneBinary());

        [Fact(Skip = "Pending")]
        public Task ThrowsInvalidOperationException() => Should.ThrowAsync<InvalidOperationException>(GetDecision);

        [Fact(Skip = "Pending")]
        public async Task SaysTheProfileDoesNotSupportDecisions()
            => (await Record.ExceptionAsync(GetDecision))!.Message.ShouldContain("support decision");
    }

    #endregion
}
