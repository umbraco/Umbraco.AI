using System.Text.Json;
using System.Text.RegularExpressions;

using Microsoft.Extensions.AI;

using Umbraco.AI.Agent.Core.Memory;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Records on stored content whose run produced it, for the content only that person may act on or read: a
/// tool approval request, and a memory tool's call and result. The row's sender column is only set on user messages, and
/// the last user message before a reply isn't always who ran it (the owner can regenerate a member's).
/// </summary>
internal static partial class AIRunSender
{
    internal const string PropertyKey = "umbraco.ai.runSender";

    internal static bool IsMemoryTool(string name)
        => name is AIMemoryTools.RememberName or AIMemoryTools.ForgetName;

    /// <summary>The tool call <paramref name="content"/> is or carries, or null.</summary>
    internal static FunctionCallContent? CallOf(AIContent content)
        => content switch
        {
            FunctionCallContent plain => plain,
            ToolApprovalRequestContent request => request.ToolCall as FunctionCallContent,
            ToolApprovalResponseContent response => response.ToolCall as FunctionCallContent,
            _ => null,
        };

    /// <summary>
    /// The memory tool call <paramref name="content"/> is or carries, or null. A tool that needs approval wraps
    /// every call of its reply in approval requests and responses, memory calls included.
    /// </summary>
    internal static FunctionCallContent? MemoryCallOf(AIContent content)
        => CallOf(content) is { } call && IsMemoryTool(call.Name) ? call : null;

    /// <summary>
    /// Stamps one run's approval requests and memory calls (the ones inside approvals included), and every other
    /// call and result with the same id as one of those calls, as ids can repeat. Every other call is stamped
    /// too when the sender is known. A stamp
    /// already there is kept, so a call rebuilt by another person's run stays the original sender's.
    /// </summary>
    /// <param name="runMessages">All the messages the run adds to the chat.</param>
    /// <param name="senderUserKey">Whose run it was, or <see cref="Guid.Empty"/> when that isn't known.</param>
    internal static void Stamp(IReadOnlyList<ChatMessage> runMessages, Guid senderUserKey)
    {
        var contents = runMessages.SelectMany(m => m.Contents).ToList();
        var memoryCallIds = contents.Select(MemoryCallOf).OfType<FunctionCallContent>().Select(c => c.CallId).ToHashSet(StringComparer.Ordinal);

        foreach (var content in contents)
        {
            if (content is ToolApprovalRequestContent
                || (content is FunctionResultContent result && memoryCallIds.Contains(result.CallId)))
            {
                Set(content, senderUserKey);
            }

            if (CallOf(content) is { } call && memoryCallIds.Contains(call.CallId))
            {
                Set(call, senderUserKey);
            }

            // Every call says whose run made it, so only they can send its result back.
            if (content is FunctionCallContent made && senderUserKey != Guid.Empty)
            {
                Set(made, senderUserKey);
            }
        }
    }

    /// <summary>
    /// Whether every stamp in a stored row's JSON is <paramref name="userKey"/>'s. Works on a row that can't be
    /// read back; anything unexpected after the key counts as someone else's.
    /// </summary>
    internal static bool IsOnlyStampedBy(string contentJson, Guid userKey)
        => StampPattern().Matches(contentJson)
            .All(m => Guid.TryParse(m.Groups["key"].Value, out var key) && key == userKey);

    [GeneratedRegex("""umbraco\.ai\.runSender("\s*:\s*"(?<key>[^"]*))?""", RegexOptions.CultureInvariant)]
    private static partial Regex StampPattern();

    private static void Set(AIContent content, Guid senderUserKey)
    {
        if (Of(content) is null)
        {
            content.AdditionalProperties ??= new AdditionalPropertiesDictionary();
            content.AdditionalProperties[PropertyKey] = senderUserKey.ToString();
        }
    }

    /// <summary>The stamped sender, or null on content stored without one.</summary>
    internal static Guid? Of(AIContent content)
    {
        if (content.AdditionalProperties?.TryGetValue(PropertyKey, out var value) != true)
        {
            return null;
        }

        var text = value is JsonElement { ValueKind: JsonValueKind.String } json ? json.GetString() : value as string;
        return Guid.TryParse(text, out var key) ? key : null;
    }
}
