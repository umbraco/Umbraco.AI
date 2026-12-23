using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Extensions.AI;

using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Core.Tools;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Blanks memory text a person may not see in stored messages, before they read them or before their run sends
/// them to the model. The <c>remember</c> and <c>forget</c> calls and results are stored in the chat, the calls
/// sometimes inside tool approval requests and responses.
/// </summary>
/// <remarks>
/// <para>
/// Each call and each result is judged on its own; nothing one of them says ever opens another. Call ids can
/// repeat or be missing, so which result answers which call can't be known.
/// </para>
/// <list type="bullet">
/// <item>A call's text shows only to the person whose run made it. Others read a shared memory in its result.</item>
/// <item>
/// A result that names its memory says who may read it: a personal one the person it is about, one saved in a
/// shared space anyone who can read the chat, a held one whoever the memory service lets read it now.
/// </item>
/// <item>Any other result (a failed save, one that can't be parsed) shows only to the person whose run it was.</item>
/// </list>
/// <para>
/// Whose run it was is stamped on new content (<see cref="AIRunSender"/>). Content without
/// a stamp is from before chats had several senders, so it is the first sender's, and only up to anyone else's
/// first message. When whose it was isn't known, the text shows to nobody.
/// </para>
/// <para>
/// Stored messages are never changed. A hidden held memory keeps <c>status: "held"</c> and its id with empty
/// text, which the chat UI shows as "held for the owner". Other hidden results are marked <c>private: true</c>
/// and keep no id.
/// </para>
/// </remarks>
internal sealed class AIMemoryTextRedactor
{
    private const string TextKey = "text";

    private readonly IAIMemoryService _memoryService;
    private readonly AIMemorySpaceResolverCollection _spaceResolvers;

    public AIMemoryTextRedactor(IAIMemoryService memoryService, AIMemorySpaceResolverCollection spaceResolvers)
    {
        _memoryService = memoryService;
        _spaceResolvers = spaceResolvers;
    }

    private enum Verdict
    {
        Show,
        HideHeld,
        HidePrivate,
    }

    /// <summary>Whether any row could hold memory text. A cheap check, as most chats never call a memory tool.</summary>
    public static bool MayHoldMemoryText(IReadOnlyList<AIMessage> messages)
        => messages.Any(MayHoldMemoryText);

    private static bool MayHoldMemoryText(AIMessage message)
        => message.ContentJson.Contains(AIMemoryTools.RememberName, StringComparison.Ordinal)
           || message.ContentJson.Contains(AIMemoryTools.ForgetName, StringComparison.Ordinal);

    // Whether nobody but the owner sent or ran anything in the chat. Read from the raw rows, so one that can't be
    // read back counts too. A hand-over writes the old owner onto the messages they sent, so one shows up here.
    private static bool IsOnlyOwners(IReadOnlyList<AIMessage> messages, Guid ownerUserKey)
        => messages.All(m => (m.SenderUserKey is null || m.SenderUserKey == ownerUserKey)
                             && AIRunSender.IsOnlyStampedBy(m.ContentJson, ownerUserKey));

    /// <summary>
    /// Returns <paramref name="messages"/> with all memory text <paramref name="viewerUserKey"/> may not see
    /// blanked out. Rows that hold no such text come back as they were.
    /// </summary>
    /// <param name="messages">The conversation's rows in sequence order, from the start.</param>
    /// <param name="viewerUserKey">Who will see the text.</param>
    /// <param name="chatOwnerUserKey">Who sent the rows stored with no sender.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<IReadOnlyList<AIMessage>> RedactAsync(
        IReadOnlyList<AIMessage> messages,
        Guid viewerUserKey,
        Guid chatOwnerUserKey,
        CancellationToken cancellationToken = default)
    {
        if (!MayHoldMemoryText(messages))
        {
            return messages;
        }

        var readable = AIStoredMessageMapper.DeserializeReadable(messages);
        var (calls, results) = ReadContents(messages, readable, chatOwnerUserKey);
        var callsById = calls.ToLookup(c => c.Call.CallId, StringComparer.Ordinal);

        var changedRows = new HashSet<int>();
        var cache = new Dictionary<Guid, AIMemoryStatus?>();
        var hiddenFromTheirRunSender = new List<(string CallId, string? Text)>();

        foreach (var (row, sender, result) in results)
        {
            var node = ToObjectNode(result.Result);
            var sameIdCalls = callsById[result.CallId]
                .Where(c => sender is null || c.Sender == sender)
                .Select(c => c.Call)
                .ToList();
            if (!IsMemoryResult(result, node, sameIdCalls))
            {
                continue;
            }

            var isOwnRun = IsViewer(sender, viewerUserKey);
            var verdict = await DecideAsync(node, isOwnRun, viewerUserKey, cache, cancellationToken);
            if (verdict == Verdict.Show)
            {
                continue;
            }

            if (isOwnRun)
            {
                hiddenFromTheirRunSender.Add((result.CallId, StringOf((node?["memory"] as JsonObject)?[TextKey])));
            }

            result.Result = JsonSerializer.SerializeToElement(
                verdict == Verdict.HideHeld ? RedactHeld(node) : RedactPrivate(node));
            changedRows.Add(row);
        }

        // The viewer's own calls stay, except the text of a held memory they can no longer see. This can only
        // hide a call, never open one, and only looks at the viewer's own results.
        foreach (var (row, sender, call) in calls.Where(c => AIRunSender.IsMemoryTool(c.Call.Name)))
        {
            var isShown = IsViewer(sender, viewerUserKey)
                          && !hiddenFromTheirRunSender.Any(h => h.CallId == call.CallId
                                                                && (h.Text is null || Notes(call).Contains(h.Text.Trim())));
            if (!isShown && Blank(call))
            {
                changedRows.Add(row);
            }
        }

        // A row that can't be read back may hold memory text, so it is emptied (kept in place, so the shared view
        // still loads). It stays as it is for an owner whose chat nobody else has written in.
        var readableRows = readable.Select(r => r.Row).ToHashSet();
        var unreadableRows = viewerUserKey == chatOwnerUserKey && IsOnlyOwners(messages, chatOwnerUserKey)
            ? []
            : Enumerable.Range(0, messages.Count).Where(i => !readableRows.Contains(i)).ToList();

        if (changedRows.Count == 0 && unreadableRows.Count == 0)
        {
            return messages;
        }

        var redacted = messages.ToList();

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

    /// <summary>Whether a tool result's JSON looks like a memory tool's.</summary>
    internal static bool IsMemoryShaped(string resultJson) => LooksLikeMemoryResult(ToObjectNode(resultJson));

    /// <summary>A result that shows nothing but that it is private.</summary>
    internal static string HiddenResult() => RedactPrivate(null).ToJsonString();

    /// <summary>
    /// A memory tool result of another person's run that hasn't been stored yet, as
    /// <paramref name="viewerUserKey"/> may see it, by the same rules as a stored one.
    /// </summary>
    internal async Task<string> RedactResultForOtherAsync(
        string resultJson,
        Guid viewerUserKey,
        CancellationToken cancellationToken = default)
    {
        var node = ToObjectNode(resultJson);
        var verdict = await DecideAsync(node, isOwnRun: false, viewerUserKey, [], cancellationToken);

        return verdict switch
        {
            Verdict.Show => resultJson,
            Verdict.HideHeld => RedactHeld(node).ToJsonString(),
            _ => RedactPrivate(node).ToJsonString(),
        };
    }

    // Every tool call (plain or inside an approval) and tool result, each with whose run it was, or null.
    private static (List<(int Row, Guid? Sender, FunctionCallContent Call)> Calls,
        List<(int Row, Guid? Sender, FunctionResultContent Result)> Results) ReadContents(
        IReadOnlyList<AIMessage> messages,
        IReadOnlyList<(int Row, ChatMessage Message)> readable,
        Guid chatOwnerUserKey)
    {
        var calls = new List<(int Row, Guid? Sender, FunctionCallContent Call)>();
        var results = new List<(int Row, Guid? Sender, FunctionResultContent Result)>();
        var readableByRow = readable.ToDictionary(r => r.Row, r => r.Message);
        Guid? onlySender = null;
        var hasOneSender = true;

        for (var row = 0; row < messages.Count; row++)
        {
            if (messages[row].Role == ChatRole.User.Value)
            {
                var sender = messages[row].SenderUserKey ?? chatOwnerUserKey;
                hasOneSender &= onlySender is null || onlySender == sender;
                onlySender = hasOneSender ? sender : null;
            }

            foreach (var content in readableByRow.GetValueOrDefault(row)?.Contents ?? [])
            {
                if (AIRunSender.CallOf(content) is { } call)
                {
                    calls.Add((row, AIRunSender.Of(call) ?? AIRunSender.Of(content) ?? onlySender, call));
                }
                else if (content is FunctionResultContent result)
                {
                    results.Add((row, AIRunSender.Of(result) ?? onlySender, result));
                }
            }
        }

        return (calls, results);
    }

    private static bool IsViewer(Guid? sender, Guid viewerUserKey)
        => sender == viewerUserKey && viewerUserKey != Guid.Empty;

    // Whether a result came from a memory tool. sameIdCalls are the calls with its id in the same person's runs, or
    // in anyone's when whose result it is isn't known.
    // Where another tool used the id too, only a result that could hold memory text is taken for a memory one.
    private static bool IsMemoryResult(FunctionResultContent result, JsonObject? node, List<FunctionCallContent> sameIdCalls)
    {
        if (LooksLikeMemoryResult(node))
        {
            return true;
        }

        var memoryCalls = sameIdCalls.Where(c => AIRunSender.IsMemoryTool(c.Name)).ToList();
        return memoryCalls.Count == sameIdCalls.Count
            ? memoryCalls.Count > 0 || AIRunSender.Of(result) is not null
            : result.Result?.ToString() is { } text
              && memoryCalls.SelectMany(Notes).Any(note => text.Contains(note, StringComparison.OrdinalIgnoreCase));
    }

    // The text arguments of a memory call that aren't plain, trimmed as the memory service trims a note.
    private static IEnumerable<string> Notes(FunctionCallContent call)
        => (call.Arguments ?? new Dictionary<string, object?>())
            .Where(a => !IsPlain(a.Key, a.Value))
            .Select(a => TextOf(a.Value)?.Trim())
            .OfType<string>()
            .Where(note => note.Length > 0);

    // Blanks every argument that could hold the note, and says whether any did.
    private static bool Blank(FunctionCallContent call)
    {
        if (call.Arguments is not { } arguments || arguments.All(a => IsPlain(a.Key, a.Value) || IsEmpty(a.Value)))
        {
            return false;
        }

        call.Arguments = arguments.ToDictionary(
            a => a.Key,
            a => IsPlain(a.Key, a.Value) ? a.Value : string.Empty);
        return true;
    }

    // Only a value the tools would accept is plain: a model can put the note in any argument.
    private static bool IsPlain(string key, object? value)
        => key.ToLowerInvariant() switch
        {
            "id" or "replaces" => IsMemoryIds(value),
            "layer" => TextOf(value) is "about_you" or "space",
            "kind" => TextOf(value) is "fact" or "lesson",
            "expires" => DateOnly.TryParseExact(TextOf(value), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            _ => false,
        };

    private static string? TextOf(object? value)
        => value as string ?? (value is JsonElement { ValueKind: JsonValueKind.String } json ? json.GetString() : null);

    private static bool IsMemoryIds(object? value)
        => value switch
        {
            null => true,
            string text => IsMemoryId(text),
            IEnumerable<string> texts => texts.All(IsMemoryId),
            JsonElement { ValueKind: JsonValueKind.String } json => IsMemoryId(json.GetString()!),
            JsonElement { ValueKind: JsonValueKind.Array } json => json.EnumerateArray()
                .All(item => item.ValueKind == JsonValueKind.String && IsMemoryId(item.GetString()!)),
            _ => false,
        };

    // What the tools accept: the start of a memory's Guid, long enough to be a short id.
    private static bool IsMemoryId(string value)
    {
        var id = value.Replace("-", string.Empty).Trim();
        return id.Length == 0 || (id.Length is >= AIShortIdMap.MinLength and <= 32 && id.All(char.IsAsciiHexDigit));
    }

    private static bool IsEmpty(object? value)
        => value is null or JsonElement { ValueKind: JsonValueKind.Null } || TextOf(value) is "";

    private async Task<Verdict> DecideAsync(
        JsonObject? node,
        bool isOwnRun,
        Guid viewerUserKey,
        Dictionary<Guid, AIMemoryStatus?> cache,
        CancellationToken cancellationToken)
    {
        var status = StringOf(node?["status"]);
        if (node is null || status is null)
        {
            return isOwnRun ? Verdict.Show : Verdict.HideHeld;
        }

        if (node["memory"] is not JsonObject memory)
        {
            // Nothing was saved or forgotten, and the reason can quote what the model sent.
            return isOwnRun ? Verdict.Show : Verdict.HidePrivate;
        }

        var spaceType = StringOf(memory["spaceType"]);
        var hasSpaceKey = Guid.TryParse(StringOf(memory["spaceKey"]), out var spaceKey);

        if (spaceType is not null && !AIMemorySpaceTypes.IsShared(spaceType))
        {
            return hasSpaceKey && IsViewer(spaceKey, viewerUserKey) ? Verdict.Show : Verdict.HidePrivate;
        }

        if (spaceType is not null && status != AIMemoryToolStatuses.Held)
        {
            return Verdict.Show;
        }

        if (!Guid.TryParse(StringOf(memory["id"]), out var id))
        {
            return Verdict.HideHeld;
        }

        // The service only returns a held memory to someone who can change its space.
        var current = await GetStatusAsync(id, viewerUserKey, cache, cancellationToken);
        if (current is AIMemoryStatus.Active or AIMemoryStatus.Held)
        {
            return Verdict.Show;
        }

        // Discarded: the person whose run saved it still sees what they saw, while they can change the space.
        return isOwnRun
               && spaceType is not null
               && hasSpaceKey
               && _spaceResolvers.FindOwner(spaceType) is { } resolver
               && await resolver.CanWriteSpaceAsync(new AIMemorySpace(spaceType, spaceKey), viewerUserKey, cancellationToken)
            ? Verdict.Show
            : Verdict.HideHeld;
    }

    private async Task<AIMemoryStatus?> GetStatusAsync(
        Guid id,
        Guid viewerUserKey,
        Dictionary<Guid, AIMemoryStatus?> cache,
        CancellationToken cancellationToken)
    {
        if (!cache.TryGetValue(id, out var status))
        {
            var found = await _memoryService.GetMemoryAsync(id, viewerUserKey, cancellationToken);
            status = found is { Success: true, Result: { } memory } ? memory.Status : null;
            cache[id] = status;
        }

        return status;
    }

    // A failed save has no memory, and its reason can quote the note.
    private static bool LooksLikeMemoryResult(JsonObject? node)
        => StringOf(node?["status"]) is { } status
           && (status == AIMemoryToolStatuses.NotSaved
               || (node!["memory"] is JsonObject memory && memory[TextKey] is not null));

    private static string? StringOf(JsonNode? node)
        => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    // Keeps the shape the chat note reads (status held, a memory id, no text) so it shows "held for the owner".
    private static JsonObject RedactHeld(JsonObject? node)
    {
        var memory = node?["memory"] as JsonObject ?? new JsonObject { ["id"] = Guid.Empty.ToString() };
        node?.Remove("memory");
        memory[TextKey] = string.Empty;
        memory.Remove("holdReason");
        return new JsonObject { ["status"] = AIMemoryToolStatuses.Held, ["memory"] = memory };
    }

    // Says that something was remembered (or not), and nothing about what.
    private static JsonObject RedactPrivate(JsonObject? node)
    {
        var redacted = new JsonObject
        {
            ["status"] = StringOf(node?["status"]),
            ["private"] = true,
        };

        if (node?["memory"] is JsonObject memory)
        {
            redacted["memory"] = new JsonObject
            {
                ["id"] = Guid.Empty.ToString(),
                [TextKey] = string.Empty,
                ["spaceType"] = StringOf(memory["spaceType"]),
            };
        }

        return redacted;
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
