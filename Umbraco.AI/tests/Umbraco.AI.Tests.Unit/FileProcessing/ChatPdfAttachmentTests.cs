// MT8 - Chat PDFs go to the model as it can read them (AC1-AC6)
//
// AC1-AC4 go through a chat capability's CreateClientAsync, which installs DeclaredInputChatClient.
// AC5-AC6 go through AIFileProcessingChatClient, which owns the extension check and the
// 100,000-character cap. The capability base gets the handler collection from StaticServiceProvider.Instance.
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.FileProcessing;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Tests.Common.Fakes;
using Umbraco.AI.Tests.Unit.Api.Management;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;

namespace Umbraco.AI.Tests.Unit.FileProcessing;

[Collection(nameof(StaticServiceProviderTestCollection))]
public class ChatPdfAttachmentTests : IDisposable
{
    private static readonly FakeProviderSettings Settings = new();
    private readonly IServiceProvider? _originalServiceProvider = StaticServiceProvider.Instance;
    private string _pdfText = "Extracted PDF text";
    private bool _pdfThrows;

    public ChatPdfAttachmentTests()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new AIFileProcessingHandlerCollection(() => [new PdfTextHandler(() => _pdfThrows ? throw new InvalidOperationException("encrypted") : _pdfText)]));
        StaticServiceProvider.Instance = services.BuildServiceProvider();
    }

    public void Dispose() => StaticServiceProvider.Instance = _originalServiceProvider!;

    private static List<ChatMessage> MessageWithPdf()
        => [new(ChatRole.User, [new TextContent("Summarise"), new DataContent(new byte[] { 1, 2, 3 }, "application/pdf") { Name = "terms.pdf" }])];

    private async Task<CapturingChatClient> SendAsync(bool? declaresPdf)
    {
        var inner = new CapturingChatClient();
        IAIChatCapability capability = new InputDeclaringChatCapability(inner, declaresPdf);
        var client = await capability.CreateClientAsync(Settings, "any-model", CancellationToken.None);
        await client.GetResponseAsync(MessageWithPdf(), new ChatOptions { ModelId = "any-model" });
        return inner;
    }

    private static IList<AIContent> SentContents(CapturingChatClient inner) => inner.LastMessages![0].Contents;

    #region Happy path

    [Fact]
    public async Task GivenAModelThatDeclaresPdfInput_ThePdfIsSentUnchanged()
        => SentContents(await SendAsync(declaresPdf: true)).OfType<DataContent>().ShouldHaveSingleItem().MediaType.ShouldBe("application/pdf");

    [Fact]
    public async Task GivenAModelThatDeclaresPdfInputFalse_ThePdfIsReplacedByTheFileMarkerAndItsText()
        => SentContents(await SendAsync(declaresPdf: false)).OfType<TextContent>().Select(t => t.Text).ShouldContain(t => t.Contains("[File: terms.pdf]") && t.Contains("Extracted PDF text"));

    [Fact]
    public async Task GivenAModelThatDoesNotDeclarePdfInput_ThePdfIsReplacedByTheFileMarkerAndItsText()
        => SentContents(await SendAsync(declaresPdf: null)).OfType<TextContent>().Select(t => t.Text).ShouldContain(t => t.Contains("[File: terms.pdf]") && t.Contains("Extracted PDF text"));

    #endregion

    #region Sad path

    [Fact]
    public async Task GivenAModelWithoutPdfSupportAndAScannedPdf_ThePdfIsReplacedByTheNoTextMessage()
    {
        _pdfText = string.Empty;

        var inner = await SendAsync(declaresPdf: false);

        SentContents(inner).OfType<TextContent>().Select(t => t.Text).ShouldContain(t => t.Contains("[File: terms.pdf]") && t.Contains("No text could be read from this PDF."));
    }

    [Fact]
    public async Task GivenAModelWithoutPdfSupportAndAPdfTheHandlerCannotOpen_ThePdfIsReplacedByTheNoTextMessage()
    {
        _pdfThrows = true;

        var inner = await SendAsync(declaresPdf: false);

        SentContents(inner).OfType<TextContent>().Select(t => t.Text).ShouldContain(t => t.Contains("[File: terms.pdf]") && t.Contains("No text could be read from this PDF."));
    }

    [Fact]
    public async Task GivenAModelWithoutPdfSupportAndALongPdf_ThePdfTextStopsAtTheChatCap()
    {
        _pdfText = new string('a', 150_000);

        var inner = await SendAsync(declaresPdf: false);

        SentContents(inner).OfType<TextContent>().Single(t => t.Text.StartsWith("[File:")).Text.Length
            .ShouldBe("[File: terms.pdf]\n".Length + 100_000 + AIFileProcessingConstants.TruncationNote.Length);
    }

    [Fact]
    public async Task GivenTheCmsAllowsPdfUploads_TheFileProcessingClientPassesThePdfThrough()
    {
        var inner = new CapturingChatClient();
        var client = CreateFileProcessingClient(inner, new ContentSettings(), new PdfTextHandler(() => "text"));

        await client.GetResponseAsync(MessageWithPdf());

        inner.LastMessages![0].Contents.OfType<DataContent>().ShouldHaveSingleItem().MediaType.ShouldBe("application/pdf");
    }

    [Fact]
    public async Task GivenTheCmsDoesNotAllowPdfUploads_TheAttachmentIsDropped()
    {
        var contentSettings = new ContentSettings();
        contentSettings.DisallowedUploadedFileExtensions.Add("pdf");
        var inner = new CapturingChatClient();
        var client = CreateFileProcessingClient(inner, contentSettings, new PdfTextHandler(() => "text"));

        await client.GetResponseAsync(MessageWithPdf());

        inner.LastMessages![0].Contents.OfType<TextContent>().ShouldHaveSingleItem().Text.ShouldBe("Summarise");
    }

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

    #endregion

    private static AIFileProcessingChatClient CreateFileProcessingClient(
        IChatClient inner, ContentSettings contentSettings, params IAIFileProcessingHandler[] handlers)
        => new(
            inner,
            new AIFileProcessingHandlerCollection(() => handlers),
            Mock.Of<IOptionsMonitor<ContentSettings>>(m => m.CurrentValue == contentSettings),
            NullLoggerFactory.Instance.CreateLogger("test"));

    private sealed class InputDeclaringChatCapability(IChatClient inner, bool? pdf)
        : AIChatCapabilityBase<FakeProviderSettings>(new FakeAIProvider())
    {
        public override AIModelInputSupport GetInputSupport(string modelId) => new() { Pdf = pdf };

        protected override Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
            FakeProviderSettings settings, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AIModelDescriptor>>([]);

        protected override IChatClient CreateClient(FakeProviderSettings settings, string? modelId) => inner;
    }

    private sealed class PdfTextHandler(Func<string> text) : IAIFileProcessingHandler
    {
        public Task<bool> CanHandleAsync(string mimeType, CancellationToken cancellationToken = default)
            => Task.FromResult(mimeType == "application/pdf");

        public Task<AIFileProcessingResult> ProcessAsync(
            ReadOnlyMemory<byte> data, string mimeType, string? filename, CancellationToken cancellationToken = default)
            => Task.FromResult(new AIFileProcessingResult(text(), false));
    }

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
