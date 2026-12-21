// Workers AI validates chat messages more strictly than OpenAI: text content must be a string, and every message
// needs a content field. These tests send real tool-call conversations through the OpenAI client and assert on the
// body that goes over the wire, so they also prove the policy is wired into the chat pipeline.

using System.ClientModel.Primitives;
using System.Text.Json.Nodes;

using Microsoft.Extensions.AI;

using Umbraco.AI.Cloudflare.Tests.Unit.Fakes;

namespace Umbraco.AI.Cloudflare.Tests.Unit;

public class CloudflareChatMessagePolicyTests
{
    private const string ChatAnswer =
        """{"id":"c1","object":"chat.completion","created":1,"model":"m","choices":[{"index":0,"message":{"role":"assistant","content":"done"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}""";

    private static async Task<JsonArray> SentMessagesAsync(params ChatMessage[] conversation)
    {
        var handler = new ScriptedHttpMessageHandler(ScriptedHttpMessageHandler.Json(ChatAnswer));
        var transport = new HttpClientPipelineTransport(new HttpClient(handler));
        var client = CloudflareProvider.CreateOpenAIClient(CloudflareTestHost.Settings(), transport)
            .GetChatClient("@cf/openai/gpt-oss-20b")
            .AsIChatClient();

        await client.GetResponseAsync(conversation);

        return JsonNode.Parse(handler.RequestBodies.Single())!["messages"]!.AsArray();
    }

    public class GivenAConversationThatReplaysToolCalls
    {
        private static readonly ChatMessage[] Conversation =
        [
            new(ChatRole.User, "What is on this page?"),
            new(ChatRole.Assistant, [new FunctionCallContent("call_1", "get_page", new Dictionary<string, object?>())]),
            new(ChatRole.Tool, [new FunctionResultContent("call_1", "Home")]),
            new(ChatRole.User, "Thanks"),
        ];

        [Fact]
        public async Task EveryMessageHasContent()
        {
            var messages = await SentMessagesAsync(Conversation);

            foreach (var message in messages)
            {
                message!["content"].ShouldNotBeNull();
            }
        }

        [Fact]
        public async Task TheToolCallMessageKeepsItsToolCallsAndGetsAnEmptyString()
        {
            var messages = await SentMessagesAsync(Conversation);

            var assistant = messages.Single(m => m!["role"]!.GetValue<string>() == "assistant")!;
            assistant["content"]!.GetValue<string>().ShouldBe(string.Empty);
            assistant["tool_calls"]!.AsArray().Count.ShouldBe(1);
        }

        [Fact]
        public async Task NoMessageSendsItsContentAsAnArray()
        {
            var messages = await SentMessagesAsync(Conversation);

            messages.Select(m => m!["content"]).ShouldAllBe(c => c is JsonValue);
        }
    }

    public class GivenAnAssistantMessageWithSeveralTextParts
    {
        [Fact]
        public async Task TheTextIsSentAsOneString()
        {
            var messages = await SentMessagesAsync(
                new ChatMessage(ChatRole.User, "hi"),
                new ChatMessage(ChatRole.Assistant, [new TextContent("one"), new TextContent("two")]),
                new ChatMessage(ChatRole.User, "again"));

            var assistant = messages.Single(m => m!["role"]!.GetValue<string>() == "assistant")!;
            assistant["content"]!.GetValue<string>().ShouldBe("one\ntwo");
        }
    }

    public class GivenABodyThatNeedsNoChanges
    {
        [Fact]
        public void ItIsNotRewritten()
        {
            CloudflareChatMessagePolicy.NormalizeBody(
                """{"model":"m","messages":[{"role":"system","content":"s"},{"role":"user","content":"u"}]}""")
                .ShouldBeNull();
        }

        [Fact]
        public void ContentWithNonTextPartsIsLeftAlone()
        {
            CloudflareChatMessagePolicy.NormalizeBody(
                """{"messages":[{"role":"user","content":[{"type":"text","text":"look"},{"type":"image_url","image_url":{"url":"https://x/y.png"}}]}]}""")
                .ShouldBeNull();
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("""{"model":"m"}""")]
        [InlineData("""{"messages":"nope"}""")]
        public void ABodyThatIsNotAChatRequestIsIgnored(string json)
        {
            CloudflareChatMessagePolicy.NormalizeBody(json).ShouldBeNull();
        }
    }

    public class GivenNullOrMissingContent
    {
        [Fact]
        public void NullContentBecomesAnEmptyString()
        {
            var result = CloudflareChatMessagePolicy.NormalizeBody(
                """{"messages":[{"role":"assistant","content":null,"tool_calls":[{"id":"1"}]}]}""");

            JsonNode.Parse(result!)!["messages"]![0]!["content"]!.GetValue<string>().ShouldBe(string.Empty);
        }

        [Fact]
        public void OtherRequestFieldsAreKept()
        {
            var result = CloudflareChatMessagePolicy.NormalizeBody(
                """{"model":"m","stream":true,"temperature":0.3,"messages":[{"role":"assistant","tool_calls":[]}]}""");

            var body = JsonNode.Parse(result!)!;
            body["model"]!.GetValue<string>().ShouldBe("m");
            body["stream"]!.GetValue<bool>().ShouldBeTrue();
            body["temperature"]!.GetValue<double>().ShouldBe(0.3);
        }
    }
}
