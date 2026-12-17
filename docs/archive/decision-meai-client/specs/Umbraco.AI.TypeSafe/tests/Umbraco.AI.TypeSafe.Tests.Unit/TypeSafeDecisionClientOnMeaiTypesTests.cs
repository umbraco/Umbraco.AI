// DEC-6 — TypeSafe Jev on IDecisionClient (AC1-AC7).
#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// Every spec gets its client through the real TypeSafeProvider and TypeSafeDecisionCapability
// (TypeSafeTestHost), with only the HttpMessageHandler scripted, and asserts on the captured Jev request
// body or the mapped M.E.AI answer. Jev answers below use the wire shape the existing TypeSafe specs pin
// ("noul" for binary; "choice"/"score" with "probabilities" and "confidence").
//
// AC1's "passes the answer checks" half runs through Core's DecisionAnswerChecker, which is internal to
// Umbraco.AI.Core and not visible here; these specs pin the half TypeSafe owns (each answer has its
// question's id and kind, in order). The checks against a real Jev are part of the T14 smoke.
//
// ASSUMPTION (T6 builder confirms/adjusts): TypeSafeTestHost.CreateClientAsync returns IDecisionClient.

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.TypeSafe.Tests.Unit.Fakes;

namespace Umbraco.AI.TypeSafe.Tests.Unit;

public class TypeSafeDecisionClientOnMeaiTypesTests
{
    private const string Usage = "\"usage\":{\"input_tokens\":1,\"output_tokens\":1}";

    private static BinaryDecisionQuestion Spam(string id = "spam") => new(id, "Is this spam?", "Promotional or scam", "A genuine comment");

    private static ChoiceDecisionQuestion Topic(string id = "topic")
        => new(id, [new DecisionCandidate("news", "News"), new DecisionCandidate("blog", "Blog")], "Which topic?");

    private static ScoreDecisionQuestion Quality(string id = "quality")
        => new(id, [new DecisionScoreLevel("low", "Low"), new DecisionScoreLevel("mid", "Medium"), new DecisionScoreLevel("high", "High")], "How good?");

    private const string BinaryJev = "{\"noul\":0.97}";
    private const string ChoiceJev = "{\"choice\":\"news\",\"probabilities\":{\"news\":0.91,\"blog\":0.09},\"confidence\":0.91}";
    private const string ScoreJev = "{\"score\":2.0,\"probabilities\":{\"0\":0.05,\"1\":0.15,\"2\":0.8},\"confidence\":0.8}";

    private static string JevAnswers(params (string Id, string Answer)[] answers)
        => "{\"model\":\"jev-latest\",\"answers\":{" + string.Join(",", answers.Select(a => $"\"{a.Id}\":{a.Answer}")) + "}," + Usage + "}";

    private static DecisionRequest Request(JsonElement? state, params DecisionQuestion[] questions) => new(questions) { State = state };

    private static async Task<(ScriptedHttpMessageHandler Handler, DecisionResponse Response)> SendAsync(DecisionRequest request, string jevResponse)
    {
        var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(jevResponse));
        var client = await TypeSafeTestHost.CreateClientAsync(handler);
        var response = await client.GetDecisionAsync(request);
        return (handler, response);
    }

    private static JsonElement SentBody(ScriptedHttpMessageHandler handler) => JsonDocument.Parse(handler.RequestBodies.Single()).RootElement;

    private static JsonElement Text(string text) => JsonSerializer.SerializeToElement(text);

    #region Happy path

    // AC1
    public class GivenABinaryQuestion
    {
        [Fact(Skip = "Pending")]
        public async Task AnswersWithABinaryAnswer()
            => (await SendAsync(Request(Text("Buy cheap pills now"), Spam()), JevAnswers(("spam", BinaryJev)))).Response
                .Answers.Single().Kind.ShouldBe(DecisionKind.Binary);
    }

    // AC1
    public class GivenAChoiceQuestion
    {
        [Fact(Skip = "Pending")]
        public async Task AnswersWithAChoiceAnswer()
            => (await SendAsync(Request(Text("Our office opens Monday"), Topic()), JevAnswers(("topic", ChoiceJev)))).Response
                .Answers.Single().Kind.ShouldBe(DecisionKind.Choice);
    }

    // AC1
    public class GivenAScoreQuestion
    {
        [Fact(Skip = "Pending")]
        public async Task AnswersWithAScoreAnswer()
            => (await SendAsync(Request(Text("A well-written article"), Quality()), JevAnswers(("quality", ScoreJev)))).Response
                .Answers.Single().Kind.ShouldBe(DecisionKind.Score);
    }

    // AC1
    public class GivenAMixedBatch
    {
        private readonly DecisionResponse _response = SendAsync(
                Request(Text("Some article"), Spam(), Topic(), Quality()),
                // Jev's answers object is keyed, not ordered; returned here out of question order on purpose.
                JevAnswers(("quality", ScoreJev), ("spam", BinaryJev), ("topic", ChoiceJev)))
            .GetAwaiter().GetResult().Response;

        [Fact(Skip = "Pending")]
        public void AnswersEachQuestionWithItsKind()
            => _response.Answers.Select(a => a.Kind).ShouldBe([DecisionKind.Binary, DecisionKind.Choice, DecisionKind.Score]);

        [Fact(Skip = "Pending")]
        public void AnswersInQuestionOrder()
            => _response.Answers.Select(a => a.QuestionId).ShouldBe(["spam", "topic", "quality"]);
    }

    // AC2
    public class GivenAJsonStringState
    {
        private readonly JsonElement _body = SentBody(SendAsync(
                Request(Text("Buy cheap pills now"), Spam()), JevAnswers(("spam", BinaryJev)))
            .GetAwaiter().GetResult().Handler);

        [Fact(Skip = "Pending")]
        public void SendsThePlainTextWithoutQuotes() => _body.GetProperty("state").GetString().ShouldBe("Buy cheap pills now");
    }

    // AC3
    public class GivenAJsonObjectState
    {
        private static readonly JsonElement State = JsonSerializer.SerializeToElement(new { title = "Spring sale", body = "Buy now" });

        private readonly JsonElement _body = SentBody(SendAsync(
                Request(State, Spam()), JevAnswers(("spam", BinaryJev)))
            .GetAwaiter().GetResult().Handler);

        [Fact(Skip = "Pending")]
        public void SendsTheObjectsRawJsonText() => _body.GetProperty("state").GetString().ShouldBe(State.GetRawText());
    }

    // AC4
    public class GivenJevReturnsConfidence091ForAChoiceAnswer
    {
        private readonly DecisionAnswer _answer = SendAsync(
                Request(Text("Our office opens Monday"), Topic()), JevAnswers(("topic", ChoiceJev)))
            .GetAwaiter().GetResult().Response.Answers.Single();

        [Fact(Skip = "Pending")]
        public void CarriesItInAdditionalProperties() => _answer.AdditionalProperties!["confidence"].ShouldBe(0.91);
    }

    // AC5
    public class GivenATypeSafeClient
    {
        private readonly DecisionClientMetadata _metadata = (DecisionClientMetadata)TypeSafeTestHost
            .CreateClientAsync(new ScriptedHttpMessageHandler())
            .GetAwaiter().GetResult()
            .GetService(typeof(DecisionClientMetadata))!;

        [Fact(Skip = "Pending")]
        public void ReportsTheProviderName() => _metadata.ProviderName.ShouldBe("typesafe");

        [Fact(Skip = "Pending")]
        public void ReportsTheDefaultModel() => _metadata.DefaultModelId.ShouldBe("jev-latest");

        [Fact(Skip = "Pending")]
        public void ReportsTheBinaryChoiceAndScoreKinds()
            => _metadata.SupportedKinds.ShouldBe([DecisionKind.Binary, DecisionKind.Choice, DecisionKind.Score], ignoreOrder: true);
    }

    // AC6
    public class GivenValidTypeSafeSettingsWhenTheConnectionIsTested
    {
        private readonly ScriptedHttpMessageHandler _handler = new(ScriptedHttpMessageHandler.Json(JevAnswers(("q", "{\"noul\":1.0}"))));

        private Task TestConnection()
            => ((IAIDecisionCapability)TypeSafeTestHost.CreateProvider(_handler).GetCapability<TypeSafeDecisionCapability>()!)
                .GetModelsAsync(new TypeSafeProviderSettings { ApiKey = TypeSafeTestHost.ApiKey, Endpoint = TypeSafeTestHost.Endpoint });

        [Fact(Skip = "Pending")]
        public Task Passes() => Should.NotThrowAsync(TestConnection);

        [Fact(Skip = "Pending")]
        public async Task SendsOneBinaryQuestion()
        {
            await TestConnection();

            JsonDocument.Parse(_handler.RequestBodies.Single()).RootElement.GetProperty("questions").EnumerateObject()
                .Select(q => q.Value.GetProperty("type").GetString()).ShouldBe(["noul"]);
        }
    }

    #endregion

    #region Sad path

    // AC7
    public class GivenARequestWithAnImageInContents
    {
        private readonly ScriptedHttpMessageHandler _handler = new(ScriptedHttpMessageHandler.Json(JevAnswers(("spam", BinaryJev))));

        private async Task Ask()
        {
            var client = await TypeSafeTestHost.CreateClientAsync(_handler);
            var request = Request(Text("Is this photo on brand?"), Spam());
            request.Contents = [new DataContent(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, "image/png") { Name = "hero.png" }];
            await client.GetDecisionAsync(request);
        }

        [Fact(Skip = "Pending")]
        public Task ThrowsNotSupportedException() => Should.ThrowAsync<NotSupportedException>(Ask);

        [Fact(Skip = "Pending")]
        public async Task SaysJevDoesNotAcceptImages() => (await Record.ExceptionAsync(Ask))!.Message.ShouldContain("accept images");

        [Fact(Skip = "Pending")]
        public async Task DoesNotCallJev()
        {
            await Record.ExceptionAsync(Ask);

            _handler.Attempts.ShouldBe(0);
        }
    }

    #endregion
}
