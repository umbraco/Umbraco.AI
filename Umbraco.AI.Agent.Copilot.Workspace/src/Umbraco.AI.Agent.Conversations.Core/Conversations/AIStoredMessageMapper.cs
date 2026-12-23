using System.Text.Json;

using Microsoft.Extensions.AI;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// The one place that knows how a <see cref="ChatMessage"/> is written to, and read back from, an
/// <see cref="AIMessage"/> row's <see cref="AIMessage.ContentJson"/> and <see cref="AIMessage.ContentText"/>.
/// </summary>
internal static class AIStoredMessageMapper
{
    /// <summary>The serialized form stored in <see cref="AIMessage.ContentJson"/>.</summary>
    internal static string Serialize(ChatMessage message)
        => JsonSerializer.Serialize(message, AIJsonUtilities.DefaultOptions);

    /// <summary>
    /// Reads a stored message back, or null when it can't be re-materialized (e.g. a custom
    /// <see cref="AIContent"/> type that was later uninstalled).
    /// </summary>
    internal static ChatMessage? TryDeserialize(string contentJson)
    {
        try
        {
            var message = JsonSerializer.Deserialize<ChatMessage>(contentJson, AIJsonUtilities.DefaultOptions);
            if (message is not null)
            {
                RestoreStringToolResults(message);
            }

            return message;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Deserialization turns a string tool result into a <see cref="JsonElement"/> of kind String, which a provider
    /// adapter then sends JSON-quoted, so the history no longer matches what the model signed. Puts the plain string
    /// back; object, array and number results stay as they are. This assumes a string result was a plain
    /// <see cref="string"/> before saving, which holds for every in-repo producer. A result that was already a
    /// <see cref="JsonElement"/> String before saving (M.E.AI's AIFunctionFactory.Create, or a resume payload in
    /// AGUIStreamingService) now comes back as a plain string.
    /// </summary>
    private static void RestoreStringToolResults(ChatMessage message)
    {
        foreach (var content in message.Contents)
        {
            if (content is FunctionResultContent { Result: JsonElement { ValueKind: JsonValueKind.String } json } result)
            {
                result.Result = json.GetString();
            }
        }
    }

    /// <summary>
    /// Deserializes each stored row once, keeping the row index beside each message that could be read (a row
    /// that can't be read is left out). Callers that make several passes over the same rows share the result.
    /// </summary>
    internal static List<(int Row, ChatMessage Message)> DeserializeReadable(IReadOnlyList<AIMessage> stored)
    {
        var readable = new List<(int Row, ChatMessage Message)>(stored.Count);
        for (var i = 0; i < stored.Count; i++)
        {
            if (TryDeserialize(stored[i].ContentJson) is { } message)
            {
                readable.Add((i, message));
            }
        }

        return readable;
    }

    /// <summary>A copy of <paramref name="row"/> that holds <paramref name="message"/> as its content.</summary>
    internal static AIMessage WithMessage(AIMessage row, ChatMessage message)
        => new()
        {
            Id = row.Id,
            ConversationId = row.ConversationId,
            Sequence = row.Sequence,
            Role = row.Role,
            AgentId = row.AgentId,
            SenderUserKey = row.SenderUserKey,
            ContentJson = Serialize(message),
            ContentText = message.Text,
            SchemaVersion = row.SchemaVersion,
            InputTokens = row.InputTokens,
            OutputTokens = row.OutputTokens,
            DateCreated = row.DateCreated,
        };

    /// <summary>
    /// Whether <paramref name="message"/> is something a person said. An approval answer is stored in the user
    /// role too, but belongs to the turn it answers.
    /// </summary>
    internal static bool IsFromUser(ChatMessage message)
        => message.Role == ChatRole.User
            && (message.Contents.Count == 0 || message.Contents.Any(c => c is not ToolApprovalResponseContent));

    /// <summary>A copy of <paramref name="message"/> with the same metadata and the given contents.</summary>
    internal static ChatMessage WithContents(ChatMessage message, IList<AIContent> contents)
        => new(message.Role, contents)
        {
            AuthorName = message.AuthorName,
            CreatedAt = message.CreatedAt,
            MessageId = message.MessageId,
            AdditionalProperties = message.AdditionalProperties,
            RawRepresentation = message.RawRepresentation,
        };
}
