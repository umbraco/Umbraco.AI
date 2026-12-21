#pragma warning disable UMBRACOAI_EXTRACTION // Exercises the experimental extraction capability

// Cloudflare AI Gateway: with a GatewayId set, chat and extraction go through
// {GatewayEndpoint}/{AccountId}/{GatewayId}/workers-ai so usage and cost show in the gateway's analytics.
// Model search and the connection check are not inference, so they keep using the Cloudflare API.

using System.ClientModel.Primitives;
using System.Net;

using Microsoft.Extensions.AI;

using Umbraco.AI.Cloudflare.Tests.Unit.Fakes;
using Umbraco.AI.Core.Extraction;

namespace Umbraco.AI.Cloudflare.Tests.Unit;

public class CloudflareGatewayTests
{
    private const string TextAnswer =
        """{"result":{"answers":{"orderId":{"value":"A-88412"}},"usage":{"input_tokens":1,"output_tokens":0}},"success":true,"errors":[],"messages":[]}""";

    private const string GatewayToken = "test-gateway-token";

    private static readonly AITextExtractionField OrderId = new() { Id = "orderId", Instructions = "The order number" };

    private static CloudflareProviderSettings GatewaySettings(string? gatewayId = "my-gateway", string? gatewayToken = null, string? gatewayEndpoint = null)
        => new()
        {
            AccountId = CloudflareTestHost.AccountId,
            ApiToken = CloudflareTestHost.ApiToken,
            GatewayId = gatewayId,
            GatewayToken = gatewayToken,
            GatewayEndpoint = gatewayEndpoint ?? "https://gateway.ai.cloudflare.com/v1",
        };

    private static async Task<HttpRequestMessage> ExtractAsync(CloudflareProviderSettings settings)
    {
        var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(TextAnswer));
        var client = await CloudflareTestHost.CreateCapability(handler).CreateClientAsync(settings, CloudflareTestHost.ModelId, default);

        await client.GetResponseAsync(new AIExtractionRequest { State = "Order A-88412", Fields = [OrderId] });

        return handler.Requests.Single();
    }

    public class GivenNoGatewayId
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void InferenceGoesStraightToWorkersAi(string? gatewayId)
        {
            var settings = GatewaySettings(gatewayId);

            CloudflareApi.BuildInferenceUri(settings, "v1", isRun: false).ShouldBe(
                new Uri("https://api.cloudflare.com/client/v4/accounts/test-account/ai/v1"));
            CloudflareApi.BuildInferenceUri(settings, "@cf/cloudflare/clairic", isRun: true).ShouldBe(
                new Uri("https://api.cloudflare.com/client/v4/accounts/test-account/ai/run/@cf/cloudflare/clairic"));
        }

        [Fact]
        public async Task ExtractionDoesNotSendTheGatewayHeader()
        {
            var request = await ExtractAsync(GatewaySettings(gatewayId: null, gatewayToken: GatewayToken));

            request.Headers.Contains(CloudflareApi.GatewayAuthHeader).ShouldBeFalse();
        }
    }

    public class GivenAGatewayId
    {
        [Fact]
        public void ChatUsesTheGatewaysOpenAiCompatibleRoute()
        {
            CloudflareApi.BuildInferenceUri(GatewaySettings(), "v1", isRun: false).ShouldBe(
                new Uri("https://gateway.ai.cloudflare.com/v1/test-account/my-gateway/workers-ai/v1"));
        }

        [Fact]
        public async Task ExtractionPostsToTheGatewaysWorkersAiRoute()
        {
            var request = await ExtractAsync(GatewaySettings());

            request.RequestUri.ShouldBe(
                new Uri("https://gateway.ai.cloudflare.com/v1/test-account/my-gateway/workers-ai/@cf/cloudflare/clairic"));
        }

        [Fact]
        public async Task ExtractionStillAuthenticatesWithTheApiToken()
        {
            var request = await ExtractAsync(GatewaySettings());

            request.Headers.Authorization!.Parameter.ShouldBe(CloudflareTestHost.ApiToken);
        }

        [Fact]
        public async Task ExtractionHonoursACustomGatewayEndpoint()
        {
            var request = await ExtractAsync(GatewaySettings(gatewayEndpoint: "https://gateway.example.test/v1/"));

            request.RequestUri!.GetLeftPart(UriPartial.Authority).ShouldBe("https://gateway.example.test");
            request.RequestUri.AbsolutePath.ShouldStartWith("/v1/test-account/my-gateway/workers-ai/");
        }

        [Fact]
        public void TheGatewayIdCannotChangeTheRoute()
        {
            var uri = CloudflareApi.BuildInferenceUri(GatewaySettings(gatewayId: "a/b"), "v1", isRun: false);

            uri.AbsolutePath.ShouldBe("/v1/test-account/a%2Fb/workers-ai/v1");
        }

        [Fact]
        public async Task ModelSearchStillUsesTheCloudflareApi()
        {
            var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(CloudflareTestHost.ModelSearchAnswer));

            await CloudflareTestHost.CreateChatCapability(handler).GetModelsAsync(GatewaySettings());

            handler.Requests.Single().RequestUri!.Host.ShouldBe("api.cloudflare.com");
        }

        [Fact]
        public async Task ModelSearchDoesNotSendTheGatewayToken()
        {
            var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(CloudflareTestHost.ModelSearchAnswer));

            await CloudflareTestHost.CreateChatCapability(handler).GetModelsAsync(GatewaySettings(gatewayToken: GatewayToken));

            handler.Requests.Single().Headers.Contains(CloudflareApi.GatewayAuthHeader).ShouldBeFalse();
        }

        [Fact]
        public async Task TheConnectionCheckDoesNotSendTheGatewayToken()
        {
            var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(CloudflareTestHost.ModelSearchAnswer));

            await CloudflareTestHost.CreateProvider(handler).EnsureConnectionValidAsync(GatewaySettings(gatewayToken: GatewayToken));

            handler.Requests.Single().Headers.Contains(CloudflareApi.GatewayAuthHeader).ShouldBeFalse();
        }
    }

    public class GivenChatThroughTheGateway
    {
        private const string ChatAnswer =
            """{"id":"c1","object":"chat.completion","created":1,"model":"m","choices":[{"index":0,"message":{"role":"assistant","content":"hi"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}""";

        private static async Task<HttpRequestMessage> ChatAsync(CloudflareProviderSettings settings)
        {
            var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(ChatAnswer));
            var transport = new HttpClientPipelineTransport(new HttpClient(handler));
            var client = CloudflareProvider.CreateOpenAIClient(settings, transport).GetChatClient("@cf/meta/llama").AsIChatClient();

            await client.GetResponseAsync("hello");

            return handler.Requests.Single();
        }

        [Fact]
        public async Task PostsToTheGatewaysChatCompletionsRoute()
        {
            var request = await ChatAsync(GatewaySettings());

            request.RequestUri.ShouldBe(
                new Uri("https://gateway.ai.cloudflare.com/v1/test-account/my-gateway/workers-ai/v1/chat/completions"));
        }

        [Fact]
        public async Task AuthenticatesWithTheApiToken()
        {
            var request = await ChatAsync(GatewaySettings());

            request.Headers.GetValues("Authorization").Single().ShouldBe($"Bearer {CloudflareTestHost.ApiToken}");
        }

        [Fact]
        public async Task SendsTheGatewayTokenAsABearerHeader()
        {
            var request = await ChatAsync(GatewaySettings(gatewayToken: GatewayToken));

            request.Headers.GetValues(CloudflareApi.GatewayAuthHeader).Single().ShouldBe($"Bearer {GatewayToken}");
        }

        [Fact]
        public async Task OmitsTheGatewayHeaderWhenNoGatewayTokenIsSet()
        {
            var request = await ChatAsync(GatewaySettings(gatewayToken: null));

            request.Headers.Contains(CloudflareApi.GatewayAuthHeader).ShouldBeFalse();
        }
    }

    public class GivenAnAuthenticatedGateway
    {
        [Fact]
        public async Task ExtractionSendsTheGatewayTokenAsABearerHeader()
        {
            var request = await ExtractAsync(GatewaySettings(gatewayToken: GatewayToken));

            request.Headers.GetValues(CloudflareApi.GatewayAuthHeader).Single().ShouldBe($"Bearer {GatewayToken}");
        }

        [Fact]
        public async Task ExtractionOmitsTheHeaderWhenNoGatewayTokenIsSet()
        {
            var request = await ExtractAsync(GatewaySettings(gatewayToken: null));

            request.Headers.Contains(CloudflareApi.GatewayAuthHeader).ShouldBeFalse();
        }

        [Fact]
        public async Task NeverPutsTheGatewayTokenInAnErrorMessage()
        {
            var body = $"Unauthorized: {GatewayToken}";
            var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(body, HttpStatusCode.Unauthorized));
            var client = await CloudflareTestHost.CreateCapability(handler)
                .CreateClientAsync(GatewaySettings(gatewayToken: GatewayToken), CloudflareTestHost.ModelId, default);

            var ex = await Should.ThrowAsync<HttpRequestException>(
                () => client.GetResponseAsync(new AIExtractionRequest { State = "Order A-88412", Fields = [OrderId] }));

            ex.Message.ShouldNotContain(GatewayToken);
        }

        [Fact]
        public void RejectsAGatewayTokenThatCouldNotBeSentAsAHeaderValue()
        {
            var settings = GatewaySettings(gatewayToken: "bad token\r\nX-Injected: 1");

            Should.Throw<InvalidOperationException>(() => CloudflareApi.ValidateSettings(settings))
                .Message.ShouldNotContain("X-Injected");
        }
    }
}
