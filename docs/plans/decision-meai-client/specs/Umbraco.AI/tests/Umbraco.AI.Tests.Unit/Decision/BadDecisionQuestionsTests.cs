#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DEC-2 — Bad questions stop before the provider (AC1-AC7).
//
// Every spec goes through the real AIDecisionService + AIDecisionClientFactory pipeline
// (DecisionPipelineHarness), so the check under test is ValidatingDecisionClient as a caller meets it.
// The provider client throws InvalidOperationException if it is ever reached, so a caller error can't
// be mistaken for a provider failure.
//
// One assertion per test: the exception type and the message's content are separate specs. The
// message specs read the exception with Record.ExceptionAsync, so they assert only on the wording.
//
// ASSUMPTIONS: as in AskDecisionsWithMeaiTypesTests (GetDecisionAsync signature, FakeDecisionClient
// and DecisionPipelineHarness on IDecisionClient).

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

public class BadDecisionQuestionsTests
{
    private static FakeDecisionClient NeverReached() => new(_ => throw new InvalidOperationException(
        "The provider client must never be reached for a caller error."));

    private static DecisionRequest Request(params DecisionQuestion[] questions) => new(questions)
    {
        State = JsonSerializer.SerializeToElement("Some text"),
    };

    private static BinaryDecisionQuestion Binary(string id) => new(id, "Is this spam?", "Clearly spam", "Clearly genuine");

    private static ChoiceDecisionQuestion Choice(params string[] candidateIds)
        => new("topic", candidateIds.Select(id => new DecisionCandidate(id, $"Candidate {id}")).ToList(), "Which topic?");

    private static ScoreDecisionQuestion Score(int levels)
        => new("quality", Enumerable.Range(0, levels).Select(i => new DecisionScoreLevel($"l{i}", $"Level {i}")).ToList(), "How good?");

    private static ScoreDecisionQuestion ScoreWithABlankLevel()
        => new("quality", [new DecisionScoreLevel("low", "Low"), new DecisionScoreLevel("high", " ")], "How good?");

    // The request is built inside the act: M.E.AI's own constructors may reject some of these shapes up
    // front, which still satisfies "ArgumentException before any provider call".
    private static Task AskAsync(FakeDecisionClient client, Func<DecisionRequest> request)
        => new DecisionPipelineHarness(client).Service.GetDecisionAsync(b => b.WithAlias("dec-2"), request());

    private static Task<ArgumentException> ThrowsAsync(Func<DecisionRequest> request)
        => Should.ThrowAsync<ArgumentException>(() => AskAsync(NeverReached(), request));

    private static async Task<string?> MessageAsync(Func<DecisionRequest> request)
        => (await Record.ExceptionAsync(() => AskAsync(NeverReached(), request)))?.Message;

    #region Sad path

    // AC1
    public class GivenAnEmptyQuestionList
    {
        private readonly FakeDecisionClient _client = NeverReached();

        [Fact(Skip = "Pending")]
        public Task ThrowsArgumentException() => ThrowsAsync(() => Request());

        [Fact(Skip = "Pending")]
        public async Task DoesNotCallTheProvider()
        {
            await Record.ExceptionAsync(() => AskAsync(_client, () => Request()));

            _client.ReceivedRequests.ShouldBeEmpty();
        }
    }

    // AC2
    public class GivenAQuestionWithABlankId
    {
        private readonly FakeDecisionClient _client = NeverReached();

        [Fact(Skip = "Pending")]
        public Task ThrowsArgumentException() => ThrowsAsync(() => Request(Binary(" ")));

        [Fact(Skip = "Pending")]
        public async Task DoesNotCallTheProvider()
        {
            await Record.ExceptionAsync(() => AskAsync(_client, () => Request(Binary(" "))));

            _client.ReceivedRequests.ShouldBeEmpty();
        }
    }

    // AC3
    public class GivenTwoQuestionsWithIdQ1
    {
        [Fact(Skip = "Pending")]
        public Task ThrowsArgumentException() => ThrowsAsync(() => Request(Binary("q1"), Binary("q1")));

        [Fact(Skip = "Pending")]
        public async Task NamesTheDuplicateId()
            => (await MessageAsync(() => Request(Binary("q1"), Binary("q1")))).ShouldContain("q1");
    }

    // AC4
    public class GivenAChoiceQuestionWithOneCandidate
    {
        [Fact(Skip = "Pending")]
        public Task ThrowsArgumentException() => ThrowsAsync(() => Request(Choice("news")));

        [Fact(Skip = "Pending")]
        public async Task SaysAChoiceNeeds2To255Candidates()
            => (await MessageAsync(() => Request(Choice("news")))).ShouldContain("255");
    }

    // AC4
    public class GivenAChoiceQuestionWith256Candidates
    {
        private static DecisionRequest TooMany() => Request(Choice(Enumerable.Range(0, 256).Select(i => $"c{i}").ToArray()));

        [Fact(Skip = "Pending")]
        public Task ThrowsArgumentException() => ThrowsAsync(TooMany);

        [Fact(Skip = "Pending")]
        public async Task SaysAChoiceNeeds2To255Candidates() => (await MessageAsync(TooMany)).ShouldContain("255");
    }

    // AC5
    public class GivenAChoiceQuestionWithTwoCandidatesOfIdNews
    {
        [Fact(Skip = "Pending")]
        public Task ThrowsArgumentException() => ThrowsAsync(() => Request(Choice("news", "news")));

        [Fact(Skip = "Pending")]
        public async Task NamesTheDuplicateCandidateId()
            => (await MessageAsync(() => Request(Choice("news", "news")))).ShouldContain("news");
    }

    // AC6
    public class GivenAScoreQuestionWithOneLevel
    {
        [Fact(Skip = "Pending")]
        public Task ThrowsArgumentException() => ThrowsAsync(() => Request(Score(1)));

        [Fact(Skip = "Pending")]
        public async Task SaysAScoreNeeds2To10Levels() => (await MessageAsync(() => Request(Score(1)))).ShouldContain("10");
    }

    // AC6
    public class GivenAScoreQuestionWithElevenLevels
    {
        [Fact(Skip = "Pending")]
        public Task ThrowsArgumentException() => ThrowsAsync(() => Request(Score(11)));

        [Fact(Skip = "Pending")]
        public async Task SaysAScoreNeeds2To10Levels() => (await MessageAsync(() => Request(Score(11)))).ShouldContain("10");
    }

    // AC7
    public class GivenAScoreLevelWithABlankDescription
    {
        [Fact(Skip = "Pending")]
        public Task ThrowsArgumentException() => ThrowsAsync(() => Request(ScoreWithABlankLevel()));

        [Fact(Skip = "Pending")]
        public async Task SaysLevelDescriptionsMustNotBeBlank()
            => (await MessageAsync(() => Request(ScoreWithABlankLevel()))).ShouldContain("description");
    }

    #endregion
}
