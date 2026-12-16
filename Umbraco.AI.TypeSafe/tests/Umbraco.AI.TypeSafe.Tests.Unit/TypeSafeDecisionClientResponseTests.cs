// DR-2 — Connect to TypeSafe AI (AC9, AC10: mapping Jev's answers back to typed answers)
#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// The adapter must not drop or reject any data Jev reports — Core's answer checks are the one place that
// rejects a malformed answer (fill zeros/re-key is the adapter's job, rejecting is Core's). So an
// out-of-range score position or an unoffered choice key is kept, not dropped or thrown on.

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.TypeSafe.Tests.Unit.Fakes;

namespace Umbraco.AI.TypeSafe.Tests.Unit;

public class TypeSafeDecisionClientResponseTests
{
    private static ChoiceDecisionQuestion AB() => new("q", [new DecisionCandidate("a", "Option a"), new DecisionCandidate("b", "Option b")], "Which?");

    private static async Task<DecisionResponse> AskAsync(DecisionQuestion question, string answer)
    {
        var client = await TypeSafeTestHost.CreateClientAsync(new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(answer)));
        return await client.GetDecisionAsync(new DecisionRequest([question]));
    }

    private static async Task<DecisionAnswer> AnswerAsync(DecisionQuestion question, string answer)
        => (await AskAsync(question, answer)).Answers.Single();

    public class GivenANoulAnswer
    {
        private readonly DecisionResponse _response = AskAsync(
            new BinaryDecisionQuestion("q", "Is this spam?"),
            """{"model":"jev-latest","answers":{"q":{"noul":0.97}},"usage":{"input_tokens":42,"output_tokens":1}}""")
            .GetAwaiter().GetResult();

        [Fact]
        public void MapsNoulToTrueProbability() => ((BinaryDecisionAnswer)_response.Answers.Single()).TrueProbability.ShouldBe(0.97);

        [Fact]
        public void MapsTheModel() => _response.ModelId.ShouldBe("jev-latest");

        [Fact]
        public void MapsInputTokens() => _response.Usage!.InputTokenCount.ShouldBe(42);

        [Fact]
        public void MapsOutputTokens() => _response.Usage!.OutputTokenCount.ShouldBe(1);
    }

    public class GivenAChoiceAnswer
    {
        private readonly ChoiceDecisionAnswer _answer = (ChoiceDecisionAnswer)AnswerAsync(
            AB(),
            """{"model":"jev-latest","answers":{"q":{"choice":"b","probabilities":{"a":0.1,"b":0.9},"confidence":0.9}},"usage":{"input_tokens":1,"output_tokens":1}}""")
            .GetAwaiter().GetResult();

        [Fact]
        public void MapsTheChosenId() => _answer.SelectedCandidateId.ShouldBe("b");

        [Fact]
        public void MapsTheProbabilitiesById() => _answer.Probabilities.Single(p => p.Id == "a").Value.ShouldBe(0.1);
    }

    public class GivenAChoiceAnswerWithNoConfidence
    {
        private readonly DecisionAnswer _answer = AnswerAsync(
            AB(),
            """{"model":"jev-latest","answers":{"q":{"choice":"b","probabilities":{"a":0.1,"b":0.9}}},"usage":{"input_tokens":1,"output_tokens":1}}""")
            .GetAwaiter().GetResult();

        [Fact]
        public void CarriesNoConfidence() => (_answer.AdditionalProperties?.ContainsKey("confidence") ?? false).ShouldBeFalse();
    }

    public class GivenAChoiceAnswerWithAKeyThatIsNotACandidate
    {
        // "c" was never offered. Core's answer checks reject this, not the adapter — the adapter keeps every
        // key Jev reports, exactly as it reported it, after the candidates.
        private readonly ChoiceDecisionAnswer _answer = (ChoiceDecisionAnswer)AnswerAsync(
            AB(),
            """{"model":"jev-latest","answers":{"q":{"choice":"a","probabilities":{"a":0.3,"b":0.3,"c":0.4},"confidence":0.9}},"usage":{"input_tokens":1,"output_tokens":1}}""")
            .GetAwaiter().GetResult();

        [Fact]
        public void KeepsTheExtraChoiceKey() => _answer.Probabilities.Single(p => p.Id == "c").Value.ShouldBe(0.4);
    }

    public class GivenAScoreAnswerWithAProbabilityKeyOutsideTheLevels
    {
        // Position "5" has no level (only 0-2 exist). Core's answer checks reject this, not the adapter —
        // the adapter keeps it under its own number.
        private readonly ScoreDecisionAnswer _answer = (ScoreDecisionAnswer)AnswerAsync(
            new ScoreDecisionQuestion("q", [new DecisionScoreLevel("poor", "Option poor"), new DecisionScoreLevel("ok", "Option ok"), new DecisionScoreLevel("good", "Option good")], "How good?"),
            """{"model":"jev-latest","answers":{"q":{"score":1.0,"probabilities":{"0":0.1,"1":0.1,"2":0.1,"5":0.7},"confidence":0.5}},"usage":{"input_tokens":1,"output_tokens":1}}""")
            .GetAwaiter().GetResult();

        [Fact]
        public void KeepsTheOutOfRangePosition() => _answer.Probabilities.Single(p => p.Id == "5").Value.ShouldBe(0.7);
    }

    public class GivenAScoreAnswerWithNoConfidence
    {
        private readonly DecisionAnswer _answer = AnswerAsync(
            new ScoreDecisionQuestion("q", [new DecisionScoreLevel("poor", "Option poor"), new DecisionScoreLevel("ok", "Option ok")], "How good?"),
            """{"model":"jev-latest","answers":{"q":{"score":1.0,"probabilities":{"0":0.5,"1":0.5}}},"usage":{"input_tokens":1,"output_tokens":1}}""")
            .GetAwaiter().GetResult();

        [Fact]
        public void CarriesNoConfidence() => (_answer.AdditionalProperties?.ContainsKey("confidence") ?? false).ShouldBeFalse();
    }

    public class GivenMalformedJson
    {
        [Fact]
        public async Task ThrowsAJsonException()
        {
            // Classification into a provider failure happens in Core's error-classifying client; the
            // provider's job is to fail loudly, not return a half-mapped response.
            await Should.ThrowAsync<JsonException>(
                () => AnswerAsync(new BinaryDecisionQuestion("q", "Is this spam?"), "{ not json"));
        }
    }

    public class GivenAnAnswerMissingTheExpectedField
    {
        [Fact]
        public async Task ThrowsAJsonException()
        {
            await Should.ThrowAsync<JsonException>(
                () => AnswerAsync(
                    new BinaryDecisionQuestion("q", "Is this spam?"),
                    """{"model":"jev-latest","answers":{"q":{}},"usage":{"input_tokens":1,"output_tokens":1}}"""));
        }
    }

    public class GivenAResponseWithNoAnswerForAnAskedQuestion
    {
        [Fact]
        public async Task ThrowsAJsonException()
        {
            await Should.ThrowAsync<JsonException>(
                () => AnswerAsync(
                    new BinaryDecisionQuestion("q", "Is this spam?"),
                    """{"model":"jev-latest","answers":{"other":{"type":"noul","noul":0.5}},"usage":{"input_tokens":1,"output_tokens":1}}"""));
        }
    }
}
