// Embedding capability: the model list comes from Cloudflare's model search with the Text Embeddings task (its
// OpenAI-compatible API has no /models route) and embedding itself goes through the OpenAI client pointed at
// {Endpoint}/accounts/{AccountId}/ai/v1.

using System.ClientModel.Primitives;
using System.Net;
using System.Text.Json.Nodes;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Memory;

using Umbraco.AI.Cloudflare.Tests.Unit.Fakes;
using Umbraco.AI.Core.Models;

namespace Umbraco.AI.Cloudflare.Tests.Unit;

public class CloudflareEmbeddingCapabilityTests
{
    private const string TwoModels =
        """{"result":[{"name":"@cf/baai/bge-m3","task":{"name":"Text Embeddings"}},{"name":"@cf/baai/bge-base-en-v1.5","task":{"name":"Text Embeddings"}}],"result_info":{"page":1,"per_page":100,"total_pages":1},"success":true,"errors":[],"messages":[]}""";

    private const string ChatModels =
        """{"result":[{"name":"@cf/meta/llama-3.3-70b-instruct-fp8-fast","task":{"name":"Text Generation"}}],"result_info":{"page":1,"per_page":100,"total_pages":1},"success":true,"errors":[],"messages":[]}""";

    private const string AuthenticationError =
        """{"result":null,"success":false,"errors":[{"code":10000,"message":"Authentication error"}],"messages":[]}""";

    private const string EmbeddingAnswer =
        """{"object":"list","data":[{"object":"embedding","index":0,"embedding":[0.1,0.2,0.3]},{"object":"embedding","index":1,"embedding":[0.4,0.5,0.6]}],"model":"m","usage":{"prompt_tokens":2,"total_tokens":2}}""";

    public class GivenAValidConnection
    {
        private readonly ScriptedHttpMessageHandler _handler = new(ScriptedHttpMessageHandler.Json(TwoModels));

        private Task<IReadOnlyList<Umbraco.AI.Core.Models.AIModelDescriptor>> ListAsync()
            => CloudflareTestHost.CreateEmbeddingCapability(_handler).GetModelsAsync(CloudflareTestHost.Settings());

        [Fact]
        public async Task ListsTheEmbeddingModelsFromTheSearch()
        {
            var models = await ListAsync();

            models.Select(m => m.Model.ModelId).ShouldBe(["@cf/baai/bge-base-en-v1.5", "@cf/baai/bge-m3"]);
        }

        [Fact]
        public async Task TagsEachModelWithTheCloudflareProvider()
        {
            var models = await ListAsync();

            models.ShouldAllBe(m => m.Model.ProviderId == "cloudflare");
        }

        [Fact]
        public async Task DropsTheCfPrefixFromTheDisplayName()
        {
            var models = await ListAsync();

            models.Select(m => m.Name).ShouldBe(["baai/bge-base-en-v1.5", "baai/bge-m3"]);
        }

        [Fact]
        public async Task SearchesTheAccountsTextEmbeddingsModels()
        {
            await ListAsync();

            var uri = _handler.Requests.Single().RequestUri!;
            uri.GetLeftPart(UriPartial.Path).ShouldBe("https://api.cloudflare.com/client/v4/accounts/test-account/ai/models/search");
            uri.Query.ShouldContain("task=Text%20Embeddings");
        }

        [Fact]
        public async Task CachesTheListSoASecondCallSendsNothing()
        {
            var cache = new MemoryCache(new MemoryCacheOptions());
            var capability = CloudflareTestHost.CreateEmbeddingCapability(_handler, cache);

            await capability.GetModelsAsync(CloudflareTestHost.Settings());
            await capability.GetModelsAsync(CloudflareTestHost.Settings());

            _handler.Attempts.ShouldBe(1);
        }
    }

    public class GivenChatAndEmbeddingModelsAreListedTogether
    {
        [Fact]
        public async Task EachListKeepsItsOwnCacheEntry()
        {
            var cache = new MemoryCache(new MemoryCacheOptions());
            var handler = new ScriptedHttpMessageHandler(
                ScriptedHttpMessageHandler.Json(ChatModels),
                ScriptedHttpMessageHandler.Json(TwoModels));

            var chat = await CloudflareTestHost.CreateChatCapability(handler, cache).GetModelsAsync(CloudflareTestHost.Settings());
            var embedding = await CloudflareTestHost.CreateEmbeddingCapability(handler, cache).GetModelsAsync(CloudflareTestHost.Settings());

            handler.Attempts.ShouldBe(2);
            chat.Select(m => m.Model.ModelId).ShouldBe(["@cf/meta/llama-3.3-70b-instruct-fp8-fast"]);
            embedding.Select(m => m.Model.ModelId).ShouldBe(["@cf/baai/bge-base-en-v1.5", "@cf/baai/bge-m3"]);
        }
    }

    public class GivenARejectedToken
    {
        [Fact]
        public async Task ThrowsWithCloudflaresOwnMessage()
        {
            var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(AuthenticationError, HttpStatusCode.Forbidden));

            var ex = await Should.ThrowAsync<HttpRequestException>(
                () => CloudflareTestHost.CreateEmbeddingCapability(handler).GetModelsAsync(CloudflareTestHost.Settings()));

            ex.Message.ShouldContain("Authentication error");
            ex.Message.ShouldNotContain(CloudflareTestHost.ApiToken);
        }
    }

    public class GivenMissingSettings
    {
        [Fact]
        public async Task RejectsAMissingTokenBeforeAnyRequest()
        {
            var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(TwoModels));

            await Should.ThrowAsync<InvalidOperationException>(
                () => CloudflareTestHost.CreateEmbeddingCapability(handler).GetModelsAsync(CloudflareTestHost.Settings(apiToken: null)));

            handler.Attempts.ShouldBe(0);
        }
    }

    public class GivenAnEmbeddingRequest
    {
        private readonly ScriptedHttpMessageHandler _handler = new(ScriptedHttpMessageHandler.Json(EmbeddingAnswer));

        private async Task<IReadOnlyList<Embedding<float>>> EmbedAsync(params string[] inputs)
        {
            var transport = new HttpClientPipelineTransport(new HttpClient(_handler));
            var generator = CloudflareProvider.CreateOpenAIClient(CloudflareTestHost.Settings(), transport)
                .GetEmbeddingClient("@cf/baai/bge-m3")
                .AsIEmbeddingGenerator();

            var result = await generator.GenerateAsync(inputs);
            return result.ToList();
        }

        [Fact]
        public async Task PostsToTheEmbeddingsRoute()
        {
            await EmbedAsync("a");

            _handler.Requests.Single().RequestUri.ShouldBe(
                new Uri("https://api.cloudflare.com/client/v4/accounts/test-account/ai/v1/embeddings"));
        }

        [Fact]
        public async Task AuthenticatesWithTheTokenAsABearerHeader()
        {
            await EmbedAsync("a");

            _handler.Requests.Single().Headers.GetValues("Authorization").Single()
                .ShouldBe($"Bearer {CloudflareTestHost.ApiToken}");
        }

        [Fact]
        public async Task SendsTheModelAndTheInputsInOrder()
        {
            await EmbedAsync("first", "second");

            var body = JsonNode.Parse(_handler.RequestBodies.Single())!;
            body["model"]!.GetValue<string>().ShouldBe("@cf/baai/bge-m3");
            body["input"]!.AsArray().Select(i => i!.GetValue<string>()).ShouldBe(["first", "second"]);
        }

        [Fact]
        public async Task ReturnsOneVectorPerInput()
        {
            var vectors = await EmbedAsync("first", "second");

            vectors.Count.ShouldBe(2);
            vectors[0].Vector.ToArray().ShouldBe([0.1f, 0.2f, 0.3f]);
            vectors[1].Vector.ToArray().ShouldBe([0.4f, 0.5f, 0.6f]);
        }
    }

    public class GivenEmbeddingsThroughTheGateway
    {
        private static CloudflareProviderSettings GatewaySettings() => new()
        {
            AccountId = CloudflareTestHost.AccountId,
            ApiToken = CloudflareTestHost.ApiToken,
            GatewayId = "my-gateway",
        };

        private static async Task<ScriptedHttpMessageHandler> EmbedAsync(CloudflareProviderSettings settings)
        {
            var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(EmbeddingAnswer));
            var transport = new HttpClientPipelineTransport(new HttpClient(handler));
            var generator = CloudflareProvider.CreateOpenAIClient(settings, transport, forEmbeddings: true)
                .GetEmbeddingClient(CloudflareApi.GetEmbeddingModelName(settings, "@cf/baai/bge-m3"))
                .AsIEmbeddingGenerator();

            await generator.GenerateAsync(["a", "b"]);
            return handler;
        }

        [Fact]
        public async Task PostsToTheGatewaysUnifiedEmbeddingsRoute()
        {
            var handler = await EmbedAsync(GatewaySettings());

            handler.Requests.Single().RequestUri.ShouldBe(
                new Uri("https://gateway.ai.cloudflare.com/v1/test-account/my-gateway/compat/embeddings"));
        }

        [Fact]
        public async Task PrefixesTheModelWithTheProvider()
        {
            var handler = await EmbedAsync(GatewaySettings());

            JsonNode.Parse(handler.RequestBodies.Single())!["model"]!.GetValue<string>().ShouldBe("workers-ai/@cf/baai/bge-m3");
        }

        [Fact]
        public async Task WithoutAGatewayTheModelIsSentAsIs()
        {
            var handler = await EmbedAsync(CloudflareTestHost.Settings());

            JsonNode.Parse(handler.RequestBodies.Single())!["model"]!.GetValue<string>().ShouldBe("@cf/baai/bge-m3");
            handler.Requests.Single().RequestUri!.AbsolutePath.ShouldBe("/client/v4/accounts/test-account/ai/v1/embeddings");
        }
    }

    public class GivenTheModelSettingsSupport
    {
        private static CloudflareEmbeddingCapability Capability()
            => CloudflareTestHost.CreateProvider().GetCapability<CloudflareEmbeddingCapability>();

        [Theory]
        [InlineData("@cf/baai/bge-m3")]
        [InlineData("@cf/baai/bge-small-en-v1.5")]
        public void DimensionsIsDeclaredUnsupported(string modelId)
        {
            Capability().GetSettingsSupport(modelId).UnsupportedProfileSettings.ShouldContain(AIProfileSettingKeys.Dimensions);
        }
    }
}
