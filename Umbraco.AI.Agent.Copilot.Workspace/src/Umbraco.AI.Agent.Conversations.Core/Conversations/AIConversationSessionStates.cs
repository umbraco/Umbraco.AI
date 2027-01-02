using System.Text.Json;
using System.Text.Json.Nodes;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// The stored form of a conversation's agent session state: one state per sender, so one person's pending tool
/// approvals and frozen memory list never reach another's run.
/// </summary>
/// <remarks>
/// A state stored before this (the session state itself) belongs to the sender written in it, else to the
/// chat's owner at the time.
/// </remarks>
internal static class AIConversationSessionStates
{
    private const string SendersKey = "senderStates";

    /// <summary>Whether <paramref name="stored"/> is a single state from before states were kept per sender.</summary>
    internal static bool IsSingleState(string? stored)
        => Parse(stored) is { } root && root[SendersKey] is not JsonObject;

    /// <summary>The state kept for <paramref name="senderUserKey"/>, or null.</summary>
    internal static JsonElement? Read(string? stored, Guid senderUserKey, Guid? chatOwnerUserKey)
        => BySender(stored, chatOwnerUserKey)[senderUserKey.ToString()] is { } state
            ? JsonSerializer.SerializeToElement(state)
            : null;

    /// <summary><paramref name="stored"/> with <paramref name="senderUserKey"/>'s state replaced.</summary>
    internal static string Write(string? stored, Guid senderUserKey, JsonElement state, Guid? chatOwnerUserKey)
    {
        var senders = BySender(stored, chatOwnerUserKey);
        senders[senderUserKey.ToString()] = JsonNode.Parse(state.GetRawText());
        return Wrap(senders);
    }

    /// <summary>
    /// Records whose a single state is, before the chat's owner changes. Returns <paramref name="stored"/>
    /// when there is none.
    /// </summary>
    internal static string? KeepUnderOwner(string? stored, Guid chatOwnerUserKey)
        => IsSingleState(stored) ? Wrap(BySender(stored, chatOwnerUserKey)) : stored;

    private static string Wrap(JsonObject senders)
        => new JsonObject { [SendersKey] = senders.DeepClone() }.ToJsonString();

    private static JsonObject BySender(string? stored, Guid? chatOwnerUserKey)
    {
        if (Parse(stored) is not { } root)
        {
            return new JsonObject();
        }

        if (root[SendersKey] is JsonObject senders)
        {
            root.Remove(SendersKey);
            return senders;
        }

        var owner = SenderWrittenIn(root) ?? chatOwnerUserKey;
        return owner is { } key ? new JsonObject { [key.ToString()] = root } : new JsonObject();
    }

    // The history provider's own entry in the session's state bag.
    private static Guid? SenderWrittenIn(JsonObject state)
        => state["stateBag"] is JsonObject bag
           && bag[typeof(ConversationChatHistoryProvider).FullName!] is JsonObject own
           && own["senderUserKey"] is JsonValue value
           && value.TryGetValue<string>(out var text)
           && Guid.TryParse(text, out var key)
            ? key
            : null;

    // A corrupt or foreign value counts as no state.
    private static JsonObject? Parse(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(stored) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
