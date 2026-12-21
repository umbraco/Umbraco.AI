#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DEC-4 — Judge images alongside text (AC1-AC3).
//
// Every spec goes through the real AIDecisionService + AIDecisionClientFactory pipeline
// (DecisionPipelineHarness); the provider client is a FakeDecisionClient that either answers or throws
// what a real provider client would.
//
// ASSUMPTIONS: as in AskDecisionsWithMeaiTypesTests. The harness's FakeAIProvider classifies with the
// shared transport mapping (ProviderErrorMapping.FromException), which maps HTTP 429 to RateLimited.

using System.Net;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

public class JudgeImagesAlongsideTextTests
{
    private const string NoImagesMessage = "TypeSafe Jev doesn't accept images";

    private static DataContent Png(string name) => new(new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 }, "image/png") { Name = name };

    private static DecisionRequest WithImages(params AIContent[] images) => new([new BinaryDecisionQuestion("brand", "Does the photo break the brand rules?", "It breaks them", "It follows them")])
    {
        State = JsonSerializer.SerializeToElement("Brand rules: no red backgrounds."),
        Contents = images.ToList(),
    };

    private static Task<DecisionResponse> AskAsync(FakeDecisionClient client, DecisionRequest request)
        => new DecisionPipelineHarness(client).Service.GetDecisionAsync(b => b.WithAlias("dec-4"), request);

    #region Happy path

    // AC1
    public class GivenTwoPngDataContentItemsAndAProviderThatAcceptsImages
    {
        private readonly AIContent[] _images = [Png("one.png"), Png("two.png")];
        private readonly FakeDecisionClient _client = new(r => new DecisionResponse([new BinaryDecisionAnswer(r.Questions[0].Id, 0.2)]));

        public GivenTwoPngDataContentItemsAndAProviderThatAcceptsImages()
            => AskAsync(_client, WithImages(_images)).GetAwaiter().GetResult();

        [Fact(Skip = "Pending")]
        public void TheProviderReceivesBothItemsInContents()
            => _client.ReceivedRequests.Single().Request.Contents.ShouldBe(_images);
    }

    #endregion

    #region Sad path

    // AC2
    public class GivenAProviderWhoseClientThrowsNotSupportedForContents
    {
        private static FakeDecisionClient Refusing() => new(_ => throw new NotSupportedException(NoImagesMessage));

        private static Task Ask() => AskAsync(Refusing(), WithImages(Png("hero.png")));

        [Fact(Skip = "Pending")]
        public Task ThrowsAIProviderException() => Should.ThrowAsync<AIProviderException>(Ask);

        [Fact(Skip = "Pending")]
        public async Task HasCategoryInvalidRequest()
            => ((AIProviderException)(await Record.ExceptionAsync(Ask))!).Category.ShouldBe(AIProviderErrorCategory.InvalidRequest);

        [Fact(Skip = "Pending")]
        public async Task CarriesTheProvidersMessage()
            => ((AIProviderException)(await Record.ExceptionAsync(Ask))!).UserMessage.ShouldContain(NoImagesMessage);
    }

    // AC3
    public class GivenAProviderWhoseClientThrowsHttp429
    {
        private static Task Ask() => AskAsync(
            new FakeDecisionClient(_ => throw new HttpRequestException("Too many requests", null, HttpStatusCode.TooManyRequests)),
            WithImages(Png("hero.png")));

        [Fact(Skip = "Pending")]
        public async Task KeepsTheRateLimitedCategory()
            => ((AIProviderException)(await Record.ExceptionAsync(Ask))!).Category.ShouldBe(AIProviderErrorCategory.RateLimited);
    }

    #endregion
}
