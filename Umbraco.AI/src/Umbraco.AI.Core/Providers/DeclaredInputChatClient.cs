using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Core.FileProcessing;
using Umbraco.Cms.Core.DependencyInjection;

namespace Umbraco.AI.Core.Providers;

/// <summary>
/// Chat client decorator that turns PDF attachments into text when the capability does not declare that
/// the target model reads PDFs natively.
/// </summary>
/// <remarks>
/// <para>
/// Silence counts as "cannot read it": only a model that declares <c>Pdf = true</c> receives the file
/// itself. The text comes from the PDF file-processing handler, so the model sees the same
/// <c>[File: name]</c> marker as for other attachments. A PDF with no readable text, or one the handler
/// cannot open (encrypted or damaged), is replaced by a short notice so the chat turn still succeeds.
/// </para>
/// <para>
/// Wrapped innermost next to <see cref="DeclaredSettingsChatClient"/>, so every caller is covered. The
/// handlers are resolved at call time, and a PDF is left unchanged when none handles it.
/// </para>
/// </remarks>
internal sealed class DeclaredInputChatClient(
    IChatClient innerClient,
    IAICapability capability,
    string? boundModelId,
    ILogger? logger)
    : DelegatingChatClient(innerClient)
{
    private const string PdfMimeType = "application/pdf";
    private const string NoTextMessage = "No text could be read from this PDF.";

    /// <inheritdoc />
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
        => await base.GetResponseAsync(
            await ConvertPdfsAsync(messages, options, cancellationToken).ConfigureAwait(false),
            options,
            cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var converted = await ConvertPdfsAsync(messages, options, cancellationToken).ConfigureAwait(false);

        await foreach (var update in base.GetStreamingResponseAsync(converted, options, cancellationToken).ConfigureAwait(false))
        {
            yield return update;
        }
    }

    private async Task<IEnumerable<ChatMessage>> ConvertPdfsAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options,
        CancellationToken cancellationToken)
    {
        var list = messages as IList<ChatMessage> ?? messages.ToList();

        if (!list.Any(m => m.Contents.Any(IsPdf)))
        {
            return list;
        }

        // Same model resolution as DeclaredSettingsChatClient: the agent runtime sends no ModelId.
        var modelId = options?.ModelId ?? boundModelId;
        if (!string.IsNullOrWhiteSpace(modelId) && capability.GetInputSupport(modelId).Pdf is true)
        {
            return list;
        }

        var handlers = StaticServiceProvider.Instance?.GetService<AIFileProcessingHandlerCollection>();
        var handler = await FindPdfHandlerAsync(handlers, cancellationToken).ConfigureAwait(false);
        if (handler is null)
        {
            return list;
        }

        var result = new List<ChatMessage>(list.Count);

        foreach (var message in list)
        {
            if (!message.Contents.Any(IsPdf))
            {
                result.Add(message);
                continue;
            }

            var contents = new List<AIContent>(message.Contents.Count);
            foreach (var content in message.Contents)
            {
                contents.Add(content is DataContent pdf && IsPdf(content)
                    ? await ToTextAsync(handler, pdf, cancellationToken).ConfigureAwait(false)
                    : content);
            }

            var converted = new ChatMessage(message.Role, contents) { AuthorName = message.AuthorName };
            foreach (var kvp in message.AdditionalProperties ?? [])
            {
                converted.AdditionalProperties ??= [];
                converted.AdditionalProperties[kvp.Key] = kvp.Value;
            }

            result.Add(converted);
        }

        return result;
    }

    private async Task<TextContent> ToTextAsync(IAIFileProcessingHandler handler, DataContent pdf, CancellationToken cancellationToken)
    {
        var label = string.IsNullOrEmpty(pdf.Name) ? string.Empty : $"[File: {pdf.Name}]\n";

        try
        {
            var processed = await handler.ProcessAsync(pdf.Data, PdfMimeType, pdf.Name, cancellationToken).ConfigureAwait(false);
            var text = string.IsNullOrWhiteSpace(processed.Content)
                ? NoTextMessage
                : AIFileProcessingText.TruncateForChat(processed.Content);

            return new TextContent(label + text);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger?.LogWarning(ex, "Could not read text from PDF \"{Filename}\"; sending a notice instead.", pdf.Name);
            return new TextContent(label + NoTextMessage);
        }
    }

    private static async Task<IAIFileProcessingHandler?> FindPdfHandlerAsync(
        AIFileProcessingHandlerCollection? handlers,
        CancellationToken cancellationToken)
    {
        if (handlers is null)
        {
            return null;
        }

        foreach (var handler in handlers)
        {
            if (await handler.CanHandleAsync(PdfMimeType, cancellationToken).ConfigureAwait(false))
            {
                return handler;
            }
        }

        return null;
    }

    private static bool IsPdf(AIContent content)
        => content is DataContent { MediaType: { } mediaType }
           && string.Equals(mediaType, PdfMimeType, StringComparison.OrdinalIgnoreCase);
}
