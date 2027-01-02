using Microsoft.Extensions.AI;

using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.AGUI.Models;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Finds the stored row that a user message a client sent in is a copy of, so it keeps that row's sender.
/// The id and the content both come from the client, so everything has to match: the id, the text, and the
/// files and links. Anything new under another person's message id is a new message.
/// </summary>
internal sealed class AIStoredUserMessages
{
    // The AG-UI media metadata key holding the id a file is stored under.
    private const string AGUIFileIdKey = "fileId";

    private readonly List<(AIMessage Row, ChatMessage Message)> _rows;

    internal AIStoredUserMessages(IEnumerable<AIMessage> stored)
        => _rows = stored
            .Where(r => r.Role == "user")
            .Select(r => (Row: r, Message: AIStoredMessageMapper.TryDeserialize(r.ContentJson)!))
            .Where(r => r.Message is not null)
            .ToList();

    /// <summary>The stored user row <paramref name="message"/> repeats, or null.</summary>
    internal AIMessage? Find(ChatMessage message)
        => Find(message.MessageId, message.Text, message.Contents.Where(c => c is not TextContent).Select(KeyOf).ToList());

    /// <summary>
    /// The stored user row <paramref name="message"/> repeats, or null. <paramref name="fileUrlOf"/> gives the
    /// URL the server serves a stored file of this conversation from, or null when it serves none.
    /// </summary>
    internal AIMessage? Find(AGUIMessage message, Func<string, string?> fileUrlOf)
    {
        if (message.ContentParts is not { Count: > 0 } parts)
        {
            return Find(message.Id, message.Content, []);
        }

        // The same text the stored row holds: M.E.AI joins a message's text parts with nothing between them.
        var text = string.Concat(parts.OfType<AGUITextInputContent>().Select(p => p.Text));

        return Find(message.Id, text, parts.Where(p => p is not AGUITextInputContent).Select(p => KeyOf(p, fileUrlOf)).ToList());
    }

    // The id is the one the sender's tab gave the message, or the row id a reloaded chat shows it under.
    private AIMessage? Find(string? messageId, string? text, IReadOnlyList<string> attachments)
    {
        if (string.IsNullOrEmpty(messageId))
        {
            return null;
        }

        var isRowId = Guid.TryParse(messageId, out var rowId);

        return _rows
            .FirstOrDefault(r => (r.Message.MessageId == messageId || (isRowId && r.Row.Id == rowId)) &&
                                 string.Equals(r.Message.Text, text ?? string.Empty, StringComparison.Ordinal) &&
                                 r.Message.Contents.Where(c => c is not TextContent).Select(KeyOf).SequenceEqual(attachments))
            .Row;
    }

    private static string KeyOf(AIContent content) => content switch
    {
        UriContent { AdditionalProperties: { } properties }
            when properties.TryGetValue(AIFileContentMarker.FileIdPropertyKey, out var value)
                 && AIFileContentMarker.TryGetFileId(value, out var fileId) => $"file:{fileId}",
        UriContent link => $"link:{link.Uri.OriginalString}",
        _ => content.GetType().Name,
    };

    // The chat shows a part from its source, and the client writes the file id beside it, so the id only counts
    // when the source is that file's own URL. Inline data is what it says it is, never a stored file.
    private static string KeyOf(AGUIInputContent part, Func<string, string?> fileUrlOf)
    {
        if (part is not AGUIMediaInputContent media)
        {
            return part.GetType().Name;
        }

        if (media.Source is not AGUIInputContentUrlSource url)
        {
            return "data";
        }

        if (media.Metadata is not { } metadata || !metadata.TryGetValue(AGUIFileIdKey, out var value))
        {
            return $"link:{url.Value}";
        }

        return AIFileContentMarker.TryGetFileId(value, out var fileId) && url.Value == fileUrlOf(fileId)
            ? $"file:{fileId}"
            : "data";
    }
}
