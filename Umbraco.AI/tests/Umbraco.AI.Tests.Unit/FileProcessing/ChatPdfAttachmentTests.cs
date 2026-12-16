// MT8 AC6 - the chat cap applies to every handler's result (AC1-AC5 arrive with T15).
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.FileProcessing;
using Umbraco.Cms.Core.Configuration.Models;

namespace Umbraco.AI.Tests.Unit.FileProcessing;

public class ChatPdfAttachmentTests
{
    [Fact]
    public async Task GivenAHandlerReturns150000Characters_TheTextStopsAtTheChatCap()
    {
        var inner = new CapturingChatClient();
        var client = CreateFileProcessingClient(inner, new ContentSettings(), new CsvHandler(new string('a', 150_000)));

        await client.GetResponseAsync([new ChatMessage(ChatRole.User, [new DataContent(new byte[] { 1 }, "text/csv") { Name = "big.csv" }])]);

        inner.LastMessages![0].Contents.OfType<TextContent>().Single().Text.ShouldEndWith("[Content truncated due to size limits]");
    }

    [Fact]
    public async Task GivenAHandlerReturns150000Characters_TheTextIsNotLongerThanTheCapPlusItsNote()
    {
        var inner = new CapturingChatClient();
        var client = CreateFileProcessingClient(inner, new ContentSettings(), new CsvHandler(new string('a', 150_000)));

        await client.GetResponseAsync([new ChatMessage(ChatRole.User, [new DataContent(new byte[] { 1 }, "text/csv") { Name = "big.csv" }])]);

        inner.LastMessages![0].Contents.OfType<TextContent>().Single().Text.Length.ShouldBe("[File: big.csv]\n".Length + 100_000 + AIFileProcessingConstants.TruncationNote.Length);
    }

    private static AIFileProcessingChatClient CreateFileProcessingClient(
        IChatClient inner, ContentSettings contentSettings, params IAIFileProcessingHandler[] handlers)
        => new(
            inner,
            new AIFileProcessingHandlerCollection(() => handlers),
            Mock.Of<IOptionsMonitor<ContentSettings>>(m => m.CurrentValue == contentSettings),
            NullLoggerFactory.Instance.CreateLogger("test"));

    private sealed class CsvHandler(string text) : IAIFileProcessingHandler
    {
        public Task<bool> CanHandleAsync(string mimeType, CancellationToken cancellationToken = default)
            => Task.FromResult(mimeType == "text/csv");

        public Task<AIFileProcessingResult> ProcessAsync(
            ReadOnlyMemory<byte> data, string mimeType, string? filename, CancellationToken cancellationToken = default)
            => Task.FromResult(new AIFileProcessingResult(text, false));
    }

    private sealed class CapturingChatClient : IChatClient
    {
        public IList<ChatMessage>? LastMessages { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> chatMessages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            LastMessages = chatMessages.ToList();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> chatMessages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastMessages = chatMessages.ToList();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "ok");
            await Task.CompletedTask;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
