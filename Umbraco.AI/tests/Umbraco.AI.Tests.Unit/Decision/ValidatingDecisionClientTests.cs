#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DR-1 — question validation limits, DR-14 — batch validation limits, on M.E.AI's types.
// The requests are built inside each act: M.E.AI's own constructors may reject some shapes up front,
// which still counts as an ArgumentException before any provider call.

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

public class ValidatingDecisionClientTests
{
    private static DecisionCandidate[] Candidates(int count)
        => Enumerable.Range(0, count).Select(i => new DecisionCandidate($"o{i}", $"Option {i}")).ToArray();

    private static DecisionScoreLevel[] Levels(int count)
        => Enumerable.Range(0, count).Select(i => new DecisionScoreLevel($"l{i}", $"Level {i}")).ToArray();

    private static DecisionRequest Request(params DecisionQuestion[] questions)
        => new(questions) { State = JsonSerializer.SerializeToElement("text") };

    private static BinaryDecisionQuestion Binary(string id) => new(id, "Is it?", "Yes", "No");

    public class GivenAValidRequest
    {
        public static TheoryData<string> Names => new()
        {
            "binary", "choice with 2 candidates", "choice with 255 candidates", "choice ids differing only by case",
            "score with 2 levels", "score with 10 levels", "two questions with unique ids",
        };

        private static DecisionRequest Build(string name) => name switch
        {
            "binary" => Request(Binary("q")),
            "choice with 2 candidates" => Request(new ChoiceDecisionQuestion("q", Candidates(2), "Pick")),
            "choice with 255 candidates" => Request(new ChoiceDecisionQuestion("q", Candidates(255), "Pick")),
            "choice ids differing only by case" => Request(new ChoiceDecisionQuestion(
                "q", [new DecisionCandidate("a", "A"), new DecisionCandidate("A", "Capital A")], "Pick")),
            "score with 2 levels" => Request(new ScoreDecisionQuestion("q", Levels(2), "Rate")),
            "score with 10 levels" => Request(new ScoreDecisionQuestion("q", Levels(10), "Rate")),
            _ => Request(Binary("a"), Binary("b")),
        };

        [Theory]
        [MemberData(nameof(Names))]
        public async Task PassesItToTheInnerClient(string name)
        {
            var inner = new FakeDecisionClient();
            var client = new ValidatingDecisionClient(inner);

            await client.GetDecisionAsync(Build(name));

            inner.ReceivedRequests.Count.ShouldBe(1);
        }
    }

    public class GivenAnInvalidRequest
    {
        public static TheoryData<string> Names => new()
        {
            "no questions", "duplicate question ids", "blank instructions", "choice with 1 candidate",
            "choice with 256 candidates", "choice with duplicate candidate ids", "choice with a blank candidate id",
            "score with 1 level", "score with 11 levels", "score with duplicate level ids", "score with a blank description",
        };

        private static DecisionRequest Build(string name) => name switch
        {
            "no questions" => Request(),
            "duplicate question ids" => Request(Binary("q"), Binary("q")),
            "blank instructions" => Request(new BinaryDecisionQuestion("q", " ", "Yes", "No")),
            "choice with 1 candidate" => Request(new ChoiceDecisionQuestion("q", Candidates(1), "Pick")),
            "choice with 256 candidates" => Request(new ChoiceDecisionQuestion("q", Candidates(256), "Pick")),
            "choice with duplicate candidate ids" => Request(new ChoiceDecisionQuestion(
                "q", [new DecisionCandidate("a", "A"), new DecisionCandidate("a", "Again")], "Pick")),
            "choice with a blank candidate id" => Request(new ChoiceDecisionQuestion(
                "q", [new DecisionCandidate("a", "A"), new DecisionCandidate(" ", "Blank")], "Pick")),
            "score with 1 level" => Request(new ScoreDecisionQuestion("q", Levels(1), "Rate")),
            "score with 11 levels" => Request(new ScoreDecisionQuestion("q", Levels(11), "Rate")),
            "score with duplicate level ids" => Request(new ScoreDecisionQuestion(
                "q", [new DecisionScoreLevel("a", "Low"), new DecisionScoreLevel("a", "High")], "Rate")),
            _ => Request(new ScoreDecisionQuestion(
                "q", [new DecisionScoreLevel("low", "Low"), new DecisionScoreLevel("high", " ")], "Rate")),
        };

        [Theory]
        [MemberData(nameof(Names))]
        public async Task ThrowsArgumentException(string name)
        {
            var client = new ValidatingDecisionClient(new FakeDecisionClient());

            await Should.ThrowAsync<ArgumentException>(() => client.GetDecisionAsync(Build(name)));
        }

        [Theory]
        [MemberData(nameof(Names))]
        public async Task NeverCallsTheInnerClient(string name)
        {
            var inner = new FakeDecisionClient();
            var client = new ValidatingDecisionClient(inner);

            await Record.ExceptionAsync(() => client.GetDecisionAsync(Build(name)));

            inner.ReceivedRequests.ShouldBeEmpty();
        }
    }
}
