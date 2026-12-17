#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DEC-3 — Provider answers are checked (AC1-AC8).
//
// The checks run in AIErrorClassifyingDecisionClient, inside tracking, so every spec goes through the
// real factory pipeline (DecisionTrackingAndChecksHarness) as ProviderAnswerChecksTests does.
//
// One assertion per test: "throws AIProviderException" and "the message names X" are separate specs;
// message specs read the exception with Record.ExceptionAsync and assert on AIProviderException's
// UserMessage.
//
// ASSUMPTIONS (T2 builder confirms/adjusts): DecisionTrackingAndChecksHarness.CreateAsync takes an
// IDecisionClient and its Client is an IDecisionClient; FakeDecisionClient takes
// Func<DecisionRequest, DecisionResponse>.

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

public class ProviderAnswerOrderAndKindChecksTests
{
    private static DecisionRequest Request(params DecisionQuestion[] questions) => new(questions)
    {
        State = JsonSerializer.SerializeToElement("Some text"),
    };

    private static BinaryDecisionQuestion Binary(string id) => new(id, $"Question {id}?", "Yes", "No");

    private static ChoiceDecisionQuestion Topic() =>
        new("topic", [new DecisionCandidate("news", "News"), new DecisionCandidate("blog", "Blog"), new DecisionCandidate("event", "Event")], "Which topic?");

    private static ScoreDecisionQuestion ThreeLevelScore() =>
        new("quality", [new DecisionScoreLevel("low", "Low"), new DecisionScoreLevel("mid", "Medium"), new DecisionScoreLevel("high", "High")], "How good?");

    private static async Task<DecisionResponse> AskAsync(DecisionRequest request, params DecisionAnswer[] answers)
    {
        var harness = await DecisionTrackingAndChecksHarness.CreateAsync(new FakeDecisionClient(_ => new DecisionResponse(answers.ToList())));
        return await harness.Client.GetDecisionAsync(request);
    }

    private static async Task<string?> UserMessageAsync(DecisionRequest request, params DecisionAnswer[] answers)
        => ((await Record.ExceptionAsync(() => AskAsync(request, answers))) as AIProviderException)?.UserMessage;

    #region Happy path

    // AC1
    public class GivenOneWellFormedAnswerPerQuestionInOrder
    {
        private readonly DecisionAnswer[] _answers =
        [
            new BinaryDecisionAnswer("q1", 0.8),
            new ChoiceDecisionAnswer("topic", "news", [new DecisionProbability("news", 0.6), new DecisionProbability("blog", 0.3), new DecisionProbability("event", 0.1)]),
            new ScoreDecisionAnswer("quality", 2, [new DecisionProbability("low", 0.1), new DecisionProbability("mid", 0.2), new DecisionProbability("high", 0.7)]),
        ];

        [Fact(Skip = "Pending")]
        public async Task ReturnsTheResponseUnchanged()
            => (await AskAsync(Request(Binary("q1"), Topic(), ThreeLevelScore()), _answers)).Answers.ShouldBe(_answers);
    }

    // AC2
    public class GivenAnUnansweredAnswerWithTheQuestionsIdAndKind
    {
        private readonly UnansweredDecisionAnswer _unanswered = new("q1", DecisionKind.Binary) { Reason = DecisionUnansweredReason.Refusal };

        [Fact(Skip = "Pending")]
        public async Task DoesNotThrow()
            => await Should.NotThrowAsync(() => AskAsync(Request(Binary("q1")), _unanswered));

        [Fact(Skip = "Pending")]
        public async Task ReturnsTheUnansweredAnswer()
            => (await AskAsync(Request(Binary("q1")), _unanswered)).Answers.Single().ShouldBeSameAs(_unanswered);
    }

    #endregion

    #region Sad path

    // AC3
    public class GivenTwoAnswersForThreeQuestions
    {
        private static DecisionRequest ThreeQuestions() => Request(Binary("q1"), Binary("q2"), Binary("q3"));

        private static DecisionAnswer[] TwoAnswers() => [new BinaryDecisionAnswer("q1", 0.5), new BinaryDecisionAnswer("q2", 0.5)];

        [Fact(Skip = "Pending")]
        public Task ThrowsAIProviderException() => Should.ThrowAsync<AIProviderException>(() => AskAsync(ThreeQuestions(), TwoAnswers()));

        [Fact(Skip = "Pending")]
        public async Task NamesTheQuestionWithNoAnswer() => (await UserMessageAsync(ThreeQuestions(), TwoAnswers())).ShouldContain("q3");
    }

    // AC4
    public class GivenTheAnswersForQ1AndQ2Swapped
    {
        [Fact(Skip = "Pending")]
        public Task ThrowsAIProviderException()
            => Should.ThrowAsync<AIProviderException>(() => AskAsync(
                Request(Binary("q1"), Binary("q2")),
                new BinaryDecisionAnswer("q2", 0.4),
                new BinaryDecisionAnswer("q1", 0.6)));
    }

    // AC5
    public class GivenABinaryQuestionAnsweredWithAChoiceAnswer
    {
        private static DecisionAnswer ChoiceAnswer()
            => new ChoiceDecisionAnswer("q1", "yes", [new DecisionProbability("yes", 0.9), new DecisionProbability("no", 0.1)]);

        [Fact(Skip = "Pending")]
        public Task ThrowsAIProviderException() => Should.ThrowAsync<AIProviderException>(() => AskAsync(Request(Binary("q1")), ChoiceAnswer()));

        [Fact(Skip = "Pending")]
        public async Task NamesTheQuestion() => (await UserMessageAsync(Request(Binary("q1")), ChoiceAnswer())).ShouldContain("q1");

        [Fact(Skip = "Pending")]
        public async Task NamesTheExpectedKind() => (await UserMessageAsync(Request(Binary("q1")), ChoiceAnswer())).ShouldContain("binary");

        [Fact(Skip = "Pending")]
        public async Task NamesTheReturnedKind() => (await UserMessageAsync(Request(Binary("q1")), ChoiceAnswer())).ShouldContain("choice");
    }

    // AC6
    public class GivenAChoiceAnswerSelectingWeather
    {
        private static DecisionAnswer Weather() => new ChoiceDecisionAnswer(
            "topic",
            "weather",
            [new DecisionProbability("news", 0.4), new DecisionProbability("blog", 0.3), new DecisionProbability("event", 0.3)]);

        [Fact(Skip = "Pending")]
        public Task ThrowsAIProviderException() => Should.ThrowAsync<AIProviderException>(() => AskAsync(Request(Topic()), Weather()));

        [Fact(Skip = "Pending")]
        public async Task NamesTheUnrecognizedCandidate() => (await UserMessageAsync(Request(Topic()), Weather())).ShouldContain("weather");
    }

    // AC7
    public class GivenAChoiceDistributionMissingACandidate
    {
        [Fact(Skip = "Pending")]
        public Task ThrowsAIProviderException()
            => Should.ThrowAsync<AIProviderException>(() => AskAsync(
                Request(Topic()),
                new ChoiceDecisionAnswer("topic", "news", [new DecisionProbability("news", 0.6), new DecisionProbability("blog", 0.4)])));
    }

    // AC7
    public class GivenAChoiceDistributionSummingTo1Point2
    {
        [Fact(Skip = "Pending")]
        public Task ThrowsAIProviderException()
            => Should.ThrowAsync<AIProviderException>(() => AskAsync(
                Request(Topic()),
                new ChoiceDecisionAnswer("topic", "news", [new DecisionProbability("news", 0.6), new DecisionProbability("blog", 0.4), new DecisionProbability("event", 0.2)])));
    }

    // AC8
    public class GivenAThreeLevelScoreAnsweredWithScore3
    {
        private static DecisionAnswer ScoreOfThree()
            => new ScoreDecisionAnswer("quality", 3, [new DecisionProbability("low", 0.0), new DecisionProbability("mid", 0.0), new DecisionProbability("high", 1.0)]);

        [Fact(Skip = "Pending")]
        public Task ThrowsAIProviderException() => Should.ThrowAsync<AIProviderException>(() => AskAsync(Request(ThreeLevelScore()), ScoreOfThree()));

        [Fact(Skip = "Pending")]
        public async Task SaysTheScoreIsOutOfRange() => (await UserMessageAsync(Request(ThreeLevelScore()), ScoreOfThree())).ShouldContain("range");
    }

    #endregion
}
