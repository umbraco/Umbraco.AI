// DR-2 — Connect to TypeSafe AI (AC9, AC9b): complete distributions from Jev's answers, in candidate/level order.
#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using Microsoft.Extensions.AI;
using Umbraco.AI.TypeSafe.Tests.Unit.Fakes;

namespace Umbraco.AI.TypeSafe.Tests.Unit;

public class TypeSafeDecisionClientGapFillTests
{
    private static async Task<DecisionAnswer> AnswerAsync(DecisionQuestion question, string jevAnswer)
    {
        var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(
            """{"model":"jev-latest","answers":{"q":""" + jevAnswer + """},"usage":{"input_tokens":1,"output_tokens":1}}"""));
        var client = await TypeSafeTestHost.CreateClientAsync(handler);

        var response = await client.GetDecisionAsync(new DecisionRequest([question]));
        return response.Answers.Single();
    }

    public class GivenJevOmitsTheMiddleScoreLevel
    {
        private readonly ScoreDecisionAnswer _answer = (ScoreDecisionAnswer)AnswerAsync(
                new ScoreDecisionQuestion("q", [new DecisionScoreLevel("poor", "Option poor"), new DecisionScoreLevel("ok", "Option ok"), new DecisionScoreLevel("good", "Option good")], "Rate it"),
                """{"score":1.6,"legend":{"0":"poor","1":"ok","2":"good"},"probabilities":{"0":0.2,"2":0.8},"confidence":0.8}""")
            .GetAwaiter().GetResult();

        [Fact]
        public void KeysProbabilitiesByLevelIdInLevelOrder() => _answer.Probabilities.Select(p => p.Id).ShouldBe(["poor", "ok", "good"]);

        [Fact]
        public void FillsTheOmittedLevelWithZero() => _answer.Probabilities.Single(p => p.Id == "ok").Value.ShouldBe(0);

        [Fact]
        public void KeepsTheReportedLevels() => _answer.Probabilities.Single(p => p.Id == "good").Value.ShouldBe(0.8);
    }

    public class GivenJevOmitsAChoiceCandidate
    {
        private readonly ChoiceDecisionAnswer _answer = (ChoiceDecisionAnswer)AnswerAsync(
                new ChoiceDecisionQuestion("q", [new DecisionCandidate("a", "Option a"), new DecisionCandidate("b", "Option b"), new DecisionCandidate("c", "Option c")], "Pick"),
                """{"choice":"a","probabilities":{"a":0.7,"b":0.3},"confidence":0.7}""")
            .GetAwaiter().GetResult();

        [Fact]
        public void FillsTheOmittedCandidateWithZero() => _answer.Probabilities.Single(p => p.Id == "c").Value.ShouldBe(0);

        [Fact]
        public void ListsProbabilitiesInCandidateOrder() => _answer.Probabilities.Select(p => p.Id).ShouldBe(["a", "b", "c"]);
    }
}
