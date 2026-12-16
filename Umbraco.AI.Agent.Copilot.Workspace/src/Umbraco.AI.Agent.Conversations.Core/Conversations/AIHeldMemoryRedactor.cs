using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Extensions.AI;

using Umbraco.AI.Agent.Core.Memory;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Strips the text of a held memory out of stored messages before a viewer who can't write that memory's
/// space reads them. A held memory is for its saver to keep or discard, so its text must not reach anyone
/// else, and the <c>remember</c> tool call and result are stored in the chat.
/// </summary>
/// <remarks>
/// Redaction happens on the way out; stored messages are never changed. Whether a result is shown is decided
/// by the memory's state at read time, through <see cref="IAIMemoryService.GetMemoryAsync"/>, which already
/// hides a held memory from a user who can't write its space: a memory that is now active (kept) is shown,
/// one that is still held and can't be seen, or is gone (discarded), is not. The redacted result keeps
/// <c>status: "held"</c> and the memory id with empty text, which the chat UI shows as "held for the owner".
/// </remarks>
internal sealed class AIHeldMemoryRedactor
{
    private const string TextKey = "text";

    private readonly IAIMemoryService _memoryService;

    public AIHeldMemoryRedactor(IAIMemoryService memoryService) => _memoryService = memoryService;

    /// <summary>
    /// Returns <paramref name="messages"/> with every held memory the viewer can't see blanked out. Rows that
    /// hold no such memory come back as they were.
    /// </summary>
    public async Task<IReadOnlyList<AIMessage>> RedactAsync(
        IReadOnlyList<AIMessage> messages,
        Guid viewerUserKey,
        CancellationToken cancellationToken = default)
    {
        // A cheap check first: most chats never call remember, so skip parsing them.
        if (!messages.Any(m => m.ContentJson.Contains(AIMemoryTools.RememberName, StringComparison.Ordinal)))
        {
            return messages;
        }

        var readable = AIStoredMessageMapper.DeserializeReadable(messages);
        var readableRows = readable.Select(r => r.Row).ToHashSet();
        var unreadableRows = Enumerable.Range(0, messages.Count)
            .Where(i => !readableRows.Contains(i)
                        && messages[i].ContentJson.Contains(AIMemoryTools.RememberName, StringComparison.Ordinal))
            .ToList();
        var rememberCalls = readable
            .SelectMany(r => r.Message.Contents.OfType<FunctionCallContent>())
            .Where(c => c.Name == AIMemoryTools.RememberName)
            .Select(c => c.CallId)
            .ToHashSet(StringComparer.Ordinal);
        if (rememberCalls.Count == 0 && unreadableRows.Count == 0)
        {
            return messages;
        }

        // Call ids whose text stays: a result was read and its memory is not a hidden held one.
        var shown = new HashSet<string>(StringComparer.Ordinal);
        var changedRows = new HashSet<int>();
        var seen = new Dictionary<Guid, bool>();

        foreach (var (row, message) in readable)
        {
            foreach (var result in message.Contents.OfType<FunctionResultContent>().Where(r => rememberCalls.Contains(r.CallId)))
            {
                // Fail closed: a result that isn't an object with a string status can't be told apart from a
                // held one, so it is redacted rather than shown.
                var node = ToObjectNode(result.Result);
                var status = StringOf(node?["status"]);
                if (node is not null && status is not null && status != AIMemoryToolStatuses.Held)
                {
                    shown.Add(result.CallId);
                    continue;
                }

                if (node is not null
                    && node["memory"] is JsonObject memory
                    && Guid.TryParse(StringOf(memory["id"]), out var id)
                    && await IsVisibleAsync(id, viewerUserKey, seen, cancellationToken))
                {
                    shown.Add(result.CallId);
                    continue;
                }

                result.Result = JsonSerializer.SerializeToElement(Redact(node ?? new JsonObject()));
                changedRows.Add(row);
            }
        }

        // A call whose result isn't in this read (a Snapshot cutoff between them) is redacted too: its
        // status can't be known.
        foreach (var (row, message) in readable)
        {
            foreach (var call in message.Contents.OfType<FunctionCallContent>()
                         .Where(c => c.Name == AIMemoryTools.RememberName && !shown.Contains(c.CallId)))
            {
                if (call.Arguments is not null && call.Arguments.ContainsKey(TextKey))
                {
                    call.Arguments = new Dictionary<string, object?>(call.Arguments) { [TextKey] = string.Empty };
                    changedRows.Add(row);
                }
            }
        }

        if (changedRows.Count == 0 && unreadableRows.Count == 0)
        {
            return messages;
        }

        var redacted = messages.ToList();

        // A row that can't be read back may hold a remember call or result, so it is emptied (kept in place,
        // so the shared view still loads).
        foreach (var row in unreadableRows)
        {
            redacted[row] = AIStoredMessageMapper.WithMessage(messages[row], new ChatMessage(new ChatRole(messages[row].Role), []));
        }

        foreach (var row in changedRows)
        {
            redacted[row] = AIStoredMessageMapper.WithMessage(
                messages[row],
                readable.First(r => r.Row == row).Message);
        }

        return redacted;
    }

    private async Task<bool> IsVisibleAsync(Guid id, Guid viewerUserKey, Dictionary<Guid, bool> seen, CancellationToken cancellationToken)
    {
        if (!seen.TryGetValue(id, out var visible))
        {
            var found = await _memoryService.GetMemoryAsync(id, viewerUserKey, cancellationToken);
            visible = found is { Success: true, Result.Status: AIMemoryStatus.Active or AIMemoryStatus.Held };
            seen[id] = visible;
        }

        return visible;
    }

    private static string? StringOf(JsonNode? node)
        => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    // Keeps the shape the chat note reads (status held, a memory id, no text) so it shows "held for the owner".
    private static JsonObject Redact(JsonObject node)
    {
        var memory = node["memory"] as JsonObject ?? new JsonObject { ["id"] = Guid.Empty.ToString() };
        node.Clear();
        memory[TextKey] = string.Empty;
        memory.Remove("holdReason");
        node["status"] = AIMemoryToolStatuses.Held;
        node["memory"] = memory;
        return node;
    }

    private static JsonObject? ToObjectNode(object? result)
    {
        try
        {
            return result switch
            {
                JsonElement { ValueKind: JsonValueKind.Object } element => JsonNode.Parse(element.GetRawText()) as JsonObject,
                string text => JsonNode.Parse(text) as JsonObject,
                _ => null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
