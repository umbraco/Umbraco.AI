// DR-2 — Connect to TypeSafe AI (AC2-AC8: what goes over the wire)
#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// The "q"-keyed body-lookup helper and the Context-based cases moved to
// TypeSafeDecisionClientBatchRequestTests. The
// per-kind criteria and model-id cases below still apply unchanged, sent through a one-question request.

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.TypeSafe.Tests.Unit.Fakes;

namespace Umbraco.AI.TypeSafe.Tests.Unit;

/// <summary>
/// Asserts on the captured request body, not on what we handed the client. The spike showed every guessed
/// detail of Jev's wire format was wrong on first contact, so these pin the confirmed shape.
/// </summary>
public class TypeSafeDecisionClientRequestTests
{
    private const string BinaryAnswer = """{"model":"jev-latest","answers":{"q":{"noul":0.97}},"usage":{"input_tokens":1,"output_tokens":1}}""";
    private const string ChoiceAnswer = """{"model":"jev-latest","answers":{"q":{"choice":"a","probabilities":{"a":1.0},"confidence":1.0}},"usage":{"input_tokens":1,"output_tokens":1}}""";
    private const string ScoreAnswer = """{"model":"jev-latest","answers":{"q":{"score":0.0,"probabilities":{"0":1.0},"confidence":1.0}},"usage":{"input_tokens":1,"output_tokens":1}}""";

    private static async Task<(ScriptedHttpMessageHandler Handler, JsonElement Question, JsonElement Body)> SendAsync(
        DecisionQuestion question,
        string answer,
        DecisionOptions? options = null)
    {
        var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(answer));
        var client = await TypeSafeTestHost.CreateClientAsync(handler);

        await client.GetDecisionAsync(new DecisionRequest([question]), options);

        var body = JsonDocument.Parse(handler.RequestBodies.Single()).RootElement;
        return (handler, body.GetProperty("questions").GetProperty("q"), body);
    }

    public class GivenABinaryQuestionWithNoCriteria
    {
        private readonly (ScriptedHttpMessageHandler Handler, JsonElement Question, JsonElement Body) _sent;

        public GivenABinaryQuestionWithNoCriteria()
            => _sent = SendAsync(new BinaryDecisionQuestion("q", "Is this spam?"), BinaryAnswer).GetAwaiter().GetResult();

        [Fact]
        public void PostsToTheSystemOneEndpoint()
        {
            _sent.Handler.Requests.Single().RequestUri.ShouldBe(new Uri("https://api.typesafe.ai/v1/systemone"));
        }

        [Fact]
        public void UsesPost()
        {
            _sent.Handler.Requests.Single().Method.ShouldBe(HttpMethod.Post);
        }

        [Fact]
        public void SendsTheApiKeyAsABearerToken()
        {
            _sent.Handler.Requests.Single().Headers.Authorization!.ToString().ShouldBe("Bearer test-api-key");
        }

        [Fact]
        public void SendsTheNoulType()
        {
            _sent.Question.GetProperty("type").GetString().ShouldBe("noul");
        }

        [Fact]
        public void OmitsTheCriteriaPropertyEntirely()
        {
            // Jev rejects "criteria": null for noul; the property must be absent, not null.
            _sent.Question.TryGetProperty("criteria", out _).ShouldBeFalse();
        }
    }

    public class GivenABinaryQuestionWithCriteria
    {
        private readonly JsonElement _criteria;

        public GivenABinaryQuestionWithCriteria()
        {
            var question = new BinaryDecisionQuestion("q", "Is this spam?", "Promotional or scam", "A genuine comment");
            _criteria = SendAsync(question, BinaryAnswer).GetAwaiter().GetResult().Question.GetProperty("criteria");
        }

        [Fact]
        public void SendsTheTrueCriteria()
        {
            _criteria.GetProperty("true").GetString().ShouldBe("Promotional or scam");
        }

        [Fact]
        public void SendsTheFalseCriteria()
        {
            _criteria.GetProperty("false").GetString().ShouldBe("A genuine comment");
        }
    }

    public class GivenAChoiceQuestion
    {
        private readonly JsonElement _question;

        public GivenAChoiceQuestion()
        {
            var question = new ChoiceDecisionQuestion("q", [new DecisionCandidate("a", "A"), new DecisionCandidate("b", "B")], "Which agent?");
            _question = SendAsync(question, ChoiceAnswer).GetAwaiter().GetResult().Question;
        }

        [Fact]
        public void SendsTheChoiceType()
        {
            _question.GetProperty("type").GetString().ShouldBe("choice");
        }

        [Fact]
        public void SendsEachCandidateIdWithItsDescription()
        {
            _question.GetProperty("criteria").GetProperty("a").GetString().ShouldBe("A");
        }
    }

    public class GivenAScoreQuestion
    {
        private readonly JsonElement _question;

        public GivenAScoreQuestion()
        {
            var question = new ScoreDecisionQuestion("q", [new DecisionScoreLevel("poor", "Option poor"), new DecisionScoreLevel("ok", "Option ok"), new DecisionScoreLevel("good", "Option good")], "How good?");
            _question = SendAsync(question, ScoreAnswer).GetAwaiter().GetResult().Question;
        }

        [Fact]
        public void SendsTheScoreType()
        {
            _question.GetProperty("type").GetString().ShouldBe("score");
        }

        [Fact]
        public void SendsTheLevelsInOrderAsCriteria()
        {
            _question.GetProperty("criteria").EnumerateArray().Select(e => e.GetString()).ShouldBe(["Option poor", "Option ok", "Option good"]);
        }
    }

    public class GivenAModelIdInTheOptions
    {
        private readonly JsonElement _body;

        public GivenAModelIdInTheOptions()
            => _body = SendAsync(
                new BinaryDecisionQuestion("q", "Is this spam?"),
                BinaryAnswer,
                new DecisionOptions { ModelId = "jev-latest" }).GetAwaiter().GetResult().Body;

        [Fact]
        public void SendsItAsTheModel()
        {
            _body.GetProperty("model").GetString().ShouldBe("jev-latest");
        }
    }

    public abstract class ImageInAQuestionPartSpecs
    {
        private static readonly AIContent Image = new DataContent(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, "image/png") { Name = "hero.png" };

        private readonly ScriptedHttpMessageHandler _handler = new(ScriptedHttpMessageHandler.Json(BinaryAnswer));

        protected static AIContent[] Text(string text) => [new TextContent(text)];

        protected static AIContent[] TextAndImage(string text) => [new TextContent(text), Image];

        protected abstract DecisionQuestion Question { get; }

        private async Task Ask()
        {
            var client = await TypeSafeTestHost.CreateClientAsync(_handler);
            await client.GetDecisionAsync(new DecisionRequest([Question]));
        }

        [Fact]
        public Task ThrowsNotSupportedException() => Should.ThrowAsync<NotSupportedException>(Ask);

        [Fact]
        public async Task SaysJevDoesNotAcceptImages() => (await Record.ExceptionAsync(Ask))!.Message.ShouldContain("accept images");

        [Fact]
        public async Task DoesNotCallJev()
        {
            await Record.ExceptionAsync(Ask);

            _handler.Attempts.ShouldBe(0);
        }
    }

    public class GivenAnImageInTheInstructions : ImageInAQuestionPartSpecs
    {
        protected override DecisionQuestion Question { get; } = new BinaryDecisionQuestion("q", TextAndImage("Is this on brand?"), Text("Yes"), Text("No"));
    }

    public class GivenAnImageInTheTrueDescription : ImageInAQuestionPartSpecs
    {
        protected override DecisionQuestion Question { get; } = new BinaryDecisionQuestion("q", Text("Is it?"), TextAndImage("Yes"), Text("No"));
    }

    public class GivenAnImageInTheFalseDescription : ImageInAQuestionPartSpecs
    {
        protected override DecisionQuestion Question { get; } = new BinaryDecisionQuestion("q", Text("Is it?"), Text("Yes"), TextAndImage("No"));
    }

    public class GivenAnImageInACandidateDescription : ImageInAQuestionPartSpecs
    {
        protected override DecisionQuestion Question { get; } = new ChoiceDecisionQuestion(
            "q", [new DecisionCandidate("a", TextAndImage("A")), new DecisionCandidate("b", "B")], "Which?");
    }

    public class GivenAnImageInALevelDescription : ImageInAQuestionPartSpecs
    {
        protected override DecisionQuestion Question { get; } = new ScoreDecisionQuestion(
            "q", [new DecisionScoreLevel("low", TextAndImage("Low")), new DecisionScoreLevel("high", "High")], "How good?");
    }
}
