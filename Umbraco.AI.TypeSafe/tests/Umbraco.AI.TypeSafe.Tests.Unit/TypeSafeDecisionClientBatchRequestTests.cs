// DR-14 — Ask several questions in one call: what goes over the wire for a DecisionRequest.
// Per-kind criteria and the plain/object state cases live in TypeSafeDecisionClientRequestTests and
// TypeSafeDecisionClientOnMeaiTypesTests.
#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.TypeSafe.Tests.Unit.Fakes;

namespace Umbraco.AI.TypeSafe.Tests.Unit;

/// <summary>Asserts on the captured request body, as TypeSafeDecisionClientRequestTests does.</summary>
public class TypeSafeDecisionClientBatchRequestTests
{
    private const string Usage = "\"usage\":{\"input_tokens\":1,\"output_tokens\":1}";

    private static async Task<(ScriptedHttpMessageHandler Handler, JsonElement Body, DecisionResponse Response)> SendAsync(
        DecisionRequest request,
        string answer)
    {
        var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(answer));
        var client = await TypeSafeTestHost.CreateClientAsync(handler);

        var response = await client.GetDecisionAsync(request);

        return (handler, JsonDocument.Parse(handler.RequestBodies.Single()).RootElement, response);
    }

    public class GivenABinaryQuestionWithIdQ1
    {
        private readonly JsonElement _body = SendAsync(
                new DecisionRequest([new BinaryDecisionQuestion("q1", "Is it?")]),
                """{"model":"jev-latest","answers":{"q1":{"noul":0.9}},""" + Usage + "}")
            .GetAwaiter().GetResult().Body;

        [Fact]
        public void KeysTheQuestionByItsId() => _body.GetProperty("questions").TryGetProperty("q1", out _).ShouldBeTrue();

        [Fact]
        public void SendsTheQuestionsOwnInstructions()
            => _body.GetProperty("questions").GetProperty("q1").GetProperty("instructions").GetString().ShouldBe("Is it?");
    }

    public class GivenARequestWithNoState
    {
        private readonly JsonElement _body = SendAsync(
                new DecisionRequest([new BinaryDecisionQuestion("first", "Is the sky blue?"), new BinaryDecisionQuestion("second", "Is grass green?")]),
                """{"model":"jev-latest","answers":{"first":{"noul":0.9},"second":{"noul":0.9}},""" + Usage + "}")
            .GetAwaiter().GetResult().Body;

        [Fact]
        public void FallsBackToTheFirstQuestionsInstructions() => _body.GetProperty("state").GetString().ShouldBe("Is the sky blue?");
    }

    public class GivenAMixedThreeQuestionRequest
    {
        private readonly (ScriptedHttpMessageHandler Handler, JsonElement Body, DecisionResponse Response) _sent = SendAsync(
                new DecisionRequest(
                [
                    new BinaryDecisionQuestion("refund", "Refund requested?"),
                    new ChoiceDecisionQuestion("category", [new DecisionCandidate("refund", "Option refund"), new DecisionCandidate("rebooking", "Option rebooking")], "What about?"),
                    new ScoreDecisionQuestion("mood", [new DecisionScoreLevel("calm", "Option calm"), new DecisionScoreLevel("angry", "Option angry")], "How frustrated?"),
                ])
                {
                    State = JsonSerializer.SerializeToElement("My flight was cancelled. Refund please."),
                },
                """
                {"model":"jev-latest","answers":{
                  "refund":{"noul":0.97},
                  "category":{"choice":"refund","probabilities":{"refund":0.8,"rebooking":0.2},"confidence":0.8},
                  "mood":{"score":0.7,"probabilities":{"0":0.3,"1":0.7},"confidence":0.7}
                },
                """ + Usage + "}")
            .GetAwaiter().GetResult();

        [Fact]
        public void MakesExactlyOneHttpCall() => _sent.Handler.Attempts.ShouldBe(1);

        [Fact]
        public void SendsAllThreeQuestions()
            => _sent.Body.GetProperty("questions").EnumerateObject().Select(p => p.Name).ShouldBe(["refund", "category", "mood"], ignoreOrder: true);
    }

    public class GivenAQuestionIdWithAQuoteAndABackslash
    {
        // Proves the id round-trips through real JSON escaping both ways: serialized into the request
        // body, then parsed back out of the response and used to match the answer to its question.
        private const string WeirdId = "a\"b\\c";

        private readonly DecisionResponse _response = SendAsync(
                new DecisionRequest([new BinaryDecisionQuestion(WeirdId, "Is it?")]),
                """{"model":"jev-latest","answers":{"a\"b\\c":{"noul":0.9}},""" + Usage + "}")
            .GetAwaiter().GetResult().Response;

        [Fact]
        public void RoundTripsTheIdThroughTheRequestAndTheAnswer() => _response.Answers.Single().QuestionId.ShouldBe(WeirdId);
    }

    public class GivenAnAnswerForAnIdWeNeverAsked
    {
        // Jev answered an id ("extra") that wasn't in Questions. The adapter must still map it, after the
        // asked ones — dropping it would hide it from Core's answer checks, which reject it as an extra.
        private readonly DecisionResponse _response = SendAsync(
                new DecisionRequest([new BinaryDecisionQuestion("asked", "Is it?")]),
                """{"model":"jev-latest","answers":{"extra":{"type":"noul","noul":0.5},"asked":{"noul":0.9}},""" + Usage + "}")
            .GetAwaiter().GetResult().Response;

        [Fact]
        public void AppendsTheUnaskedAnswerAfterTheAskedOnes() => _response.Answers.Select(a => a.QuestionId).ShouldBe(["asked", "extra"]);
    }
}
