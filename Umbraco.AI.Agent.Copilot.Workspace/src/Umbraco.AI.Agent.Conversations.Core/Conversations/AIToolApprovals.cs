using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Extensions.AI;

using Umbraco.AI.Agent.Core.Agents;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>What closed an approval request that has no stored answer.</summary>
internal enum AIToolApprovalClosure
{
    /// <summary>It was approved and the tool was about to run.</summary>
    Started,

    /// <summary>The same action was started after it was asked for.</summary>
    SameAction,

    /// <summary>Whoever asked can no longer answer it.</summary>
    AccessChanged,

    /// <summary>Whoever asked denied it.</summary>
    Denied,

    /// <summary>Whoever asked moved on without answering it.</summary>
    NotAnswered,
}

/// <summary>A request still waiting for an answer.</summary>
/// <param name="AskerUserKey">Who may answer it.</param>
/// <param name="ToolCallId">Its tool call id, or null when another request in the chat has the same one.</param>
internal sealed record AIOpenApproval(Guid AskerUserKey, string? ToolCallId);

/// <summary>An approval request in a stored chat.</summary>
/// <param name="Row">The index of the row that holds it.</param>
/// <param name="Request">The request.</param>
/// <param name="AskerUserKey">Whose run asked, and so who may answer.</param>
/// <param name="Response">The stored answer, or null.</param>
internal sealed record AIStoredApproval(
    int Row,
    ToolApprovalRequestContent Request,
    Guid AskerUserKey,
    ToolApprovalResponseContent? Response)
{
    public AIToolApprovalClosure? Closure => AIToolApprovals.ClosureOf(Request);

    /// <summary>Whether it can still be answered.</summary>
    public bool IsOpen => Response is null && Closure is null;
}

/// <summary>
/// The rules for tool approval requests in a stored chat. A request is closed by an answer, or, when nobody
/// can give one any more, by a mark on the request itself. The mark is written before an approved tool runs,
/// so it holds however the run ends.
/// </summary>
internal static class AIToolApprovals
{
    /// <summary>The content property that holds the <see cref="AIToolApprovalClosure"/>.</summary>
    internal const string ClosureKey = "umbraco.ai.approvalClosed";

    /// <summary>Text found in the stored JSON of every message that holds a request or an answer.</summary>
    internal const string ContentMarker = "toolApproval";

    private const string WaitingResult =
        "Not carried out yet: this call was made for an earlier message and waits for approval by the person who " +
        "sent that message, who may not be the person now writing. Only they can approve or deny it. It has not " +
        "been cancelled and it has not failed. Do not repeat it on their behalf or on your own. If the person now " +
        "writing asks for this action in their own message, call the tool so they get their own approval request.";

    private const string SameActionResult =
        "Not carried out from this request: the same action was started after it was asked for, so this request " +
        "was cancelled.";

    private const string AccessChangedResult =
        "Not carried out: this request was cancelled, because the person who asked for it can no longer approve it.";

    private const string StartedResult =
        "This action was approved, but what happened was not saved, so its outcome is not known. Don't say that it " +
        "succeeded or that it failed.";

    private const string DeniedResult =
        "Not carried out: the person who asked for it denied it.";

    private const string NotAnsweredResult =
        "Not carried out: the request was cancelled when the conversation moved on without an answer.";

    /// <summary>What a denial closes its request as: the person's own, or one the server added for them.</summary>
    internal static AIToolApprovalClosure ClosureFor(ToolApprovalResponseContent denial)
        => denial.Reason?.StartsWith(AIApprovalDenialHelper.AutoDeniedPrefix, StringComparison.Ordinal) == true
            ? AIToolApprovalClosure.NotAnswered
            : AIToolApprovalClosure.Denied;

    internal static AIToolApprovalClosure? ClosureOf(AIContent content)
    {
        if (content.AdditionalProperties?.TryGetValue(ClosureKey, out var value) != true)
        {
            return null;
        }

        var text = value is JsonElement { ValueKind: JsonValueKind.String } json ? json.GetString() : value as string;
        return Enum.TryParse<AIToolApprovalClosure>(text, out var closure) ? closure : null;
    }

    /// <summary>
    /// The rows without the marks on their requests, for a snapshot: a mark is made after the reply it is on.
    /// </summary>
    internal static IReadOnlyList<AIMessage> WithoutClosures(IReadOnlyList<AIMessage> rows)
        => rows.Select(row =>
        {
            if (!row.ContentJson.Contains(ClosureKey, StringComparison.Ordinal)
                || AIStoredMessageMapper.TryDeserialize(row.ContentJson) is not { } message)
            {
                return row;
            }

            foreach (var request in message.Contents.OfType<ToolApprovalRequestContent>())
            {
                request.AdditionalProperties?.Remove(ClosureKey);
            }

            return AIStoredMessageMapper.WithMessage(row, message);
        }).ToList();

    /// <summary>Marks a request closed. The first mark stays. Returns whether it changed.</summary>
    internal static bool Close(ToolApprovalRequestContent request, AIToolApprovalClosure closure)
    {
        if (ClosureOf(request) is not null)
        {
            return false;
        }

        request.AdditionalProperties ??= new AdditionalPropertiesDictionary();
        request.AdditionalProperties[ClosureKey] = closure.ToString();
        return true;
    }

    /// <summary>
    /// The requests in a chat, in order. One stored without a stamp belongs to whoever sent the message before
    /// it, or to the chat's owner.
    /// </summary>
    internal static List<AIStoredApproval> Read(
        IReadOnlyList<AIMessage> rows,
        IReadOnlyList<(int Row, ChatMessage Message)> readable,
        Guid ownerUserKey)
    {
        var requests = new List<AIStoredApproval>();
        var responses = new Dictionary<string, ToolApprovalResponseContent>(StringComparer.Ordinal);
        var lastUserSender = ownerUserKey;

        foreach (var (row, message) in readable)
        {
            if (AIStoredMessageMapper.IsFromUser(message))
            {
                lastUserSender = rows[row].SenderUserKey ?? ownerUserKey;
            }

            foreach (var content in message.Contents)
            {
                if (content is ToolApprovalRequestContent request)
                {
                    requests.Add(new AIStoredApproval(row, request, AIRunSender.Of(request) ?? lastUserSender, null));
                }
                else if (content is ToolApprovalResponseContent response)
                {
                    responses[response.RequestId] = response;
                }
            }
        }

        return requests
            .Select(a => responses.TryGetValue(a.Request.RequestId, out var response) ? a with { Response = response } : a)
            .ToList();
    }

    /// <summary>
    /// Tells each message of a whole chat where its requests stand. Call before paging: an answer can be on a
    /// later page than what it answers.
    /// </summary>
    internal static void Describe(IReadOnlyList<AIMessage> rows, Guid ownerUserKey)
    {
        var approvals = Read(rows, AIStoredMessageMapper.DeserializeReadable(rows), ownerUserKey);
        foreach (var onRow in approvals.GroupBy(a => a.Row))
        {
            rows[onRow.Key].ToolApprovals = onRow.Select(a =>
            {
                var (status, reason) = StatusOf(a);
                return new AIToolApproval
                {
                    ToolCallId = a.Request.ToolCall.CallId,
                    Status = status,
                    CancelReason = reason,
                    UserKey = a.AskerUserKey,
                    Call = a.Request.ToolCall as FunctionCallContent,
                };
            }).ToList();
        }
    }

    private static (AIToolApprovalStatus, AIToolApprovalCancelReason?) StatusOf(AIStoredApproval approval)
    {
        if (approval.Response is { } response)
        {
            if (response.Approved)
            {
                return (AIToolApprovalStatus.Approved, null);
            }
        }

        var closure = approval.Response is { } denial ? ClosureFor(denial) : approval.Closure;
        return closure switch
        {
            AIToolApprovalClosure.Denied => (AIToolApprovalStatus.Denied, null),
            AIToolApprovalClosure.NotAnswered => (AIToolApprovalStatus.Cancelled, AIToolApprovalCancelReason.NotAnswered),
            AIToolApprovalClosure.Started => (AIToolApprovalStatus.Unconfirmed, null),
            AIToolApprovalClosure.SameAction => (AIToolApprovalStatus.Cancelled, AIToolApprovalCancelReason.SameAction),
            AIToolApprovalClosure.AccessChanged => (AIToolApprovalStatus.Cancelled, AIToolApprovalCancelReason.AccessChanged),
            _ => (AIToolApprovalStatus.Waiting, null),
        };
    }

    /// <summary>
    /// The history a run gives the model: a request with no answer, in the history or in the run's own
    /// messages, becomes the call plus a result that says where it stands. Never stored.
    /// </summary>
    internal static List<ChatMessage> ToModelHistory(List<ChatMessage> history, IEnumerable<ChatMessage> runMessages)
    {
        if (!history.Any(m => m.Contents.Any(c => c is ToolApprovalRequestContent)))
        {
            return history;
        }

        var all = history.Concat(runMessages).ToList();
        var answered = all.SelectMany(m => m.Contents).OfType<ToolApprovalResponseContent>()
            .Select(r => r.RequestId)
            .ToHashSet(StringComparer.Ordinal);
        var result = new List<ChatMessage>(history.Count);

        for (var i = 0; i < history.Count; i++)
        {
            var message = history[i];
            var requests = message.Contents.OfType<ToolApprovalRequestContent>().ToList();
            var open = requests
                .Where(r => !answered.Contains(r.RequestId) && r.ToolCall is FunctionCallContent)
                .ToList();

            if (open.Count == 0)
            {
                var answeredNext = i + 1 < all.Count && all[i + 1].Contents.Any(c => c is ToolApprovalResponseContent);
                result.Add(requests.Count > 0 && !answeredNext ? WithoutTrailingThoughts(message) : message);
                continue;
            }

            result.Add(AIStoredMessageMapper.WithContents(
                message,
                message.Contents.Select(c => c is ToolApprovalRequestContent r && open.Contains(r) ? AsCall(r) : c).ToList()));
            result.Add(new ChatMessage(
                ChatRole.Tool,
                open.Select(r => (AIContent)new FunctionResultContent(r.ToolCall.CallId, ClosureOf(r) switch
                {
                    AIToolApprovalClosure.Started => StartedResult,
                    AIToolApprovalClosure.SameAction => SameActionResult,
                    AIToolApprovalClosure.AccessChanged => AccessChangedResult,
                    AIToolApprovalClosure.Denied => DeniedResult,
                    AIToolApprovalClosure.NotAnswered => NotAnsweredResult,
                    _ => WaitingResult,
                })).ToList()));
        }

        return result;
    }

    // The tool loop moves an answered call to where it was answered. Answered later, that can leave the reply
    // ending on a thought, which a provider refuses.
    private static ChatMessage WithoutTrailingThoughts(ChatMessage message)
    {
        var kept = message.Contents.Where(c => c is not ToolApprovalRequestContent).ToList();
        var thoughts = kept.AsEnumerable().Reverse().TakeWhile(c => c is TextReasoningContent).ToHashSet();

        return thoughts.Count == 0
            ? message
            : AIStoredMessageMapper.WithContents(message, message.Contents.Where(c => !thoughts.Contains(c)).ToList());
    }

    private static FunctionCallContent AsCall(ToolApprovalRequestContent request)
    {
        var call = (FunctionCallContent)request.ToolCall;
        return new FunctionCallContent(call.CallId, call.Name, call.Arguments)
        {
            InformationalOnly = true,
            AdditionalProperties = call.AdditionalProperties,
            RawRepresentation = call.RawRepresentation,
        };
    }

    /// <summary>
    /// What a call does: its tool and arguments, the same however the arguments are ordered or were read.
    /// </summary>
    internal static string ActionKey(FunctionCallContent call)
    {
        var key = new StringBuilder(call.Name).Append('\n');
        Append(key, JsonSerializer.SerializeToNode(
            call.Arguments ?? new Dictionary<string, object?>(), AIJsonUtilities.DefaultOptions));
        return key.ToString();

        static void Append(StringBuilder key, JsonNode? node)
        {
            switch (node)
            {
                case JsonObject map:
                    key.Append('{');
                    // An argument given as null is the same as one left out.
                    foreach (var (name, value) in map.Where(p => p.Value is not null).OrderBy(p => p.Key, StringComparer.Ordinal))
                    {
                        key.Append(JsonSerializer.Serialize(name)).Append(':');
                        Append(key, value);
                        key.Append(',');
                    }

                    key.Append('}');
                    break;
                case JsonArray array:
                    key.Append('[');
                    foreach (var item in array)
                    {
                        Append(key, item);
                        key.Append(',');
                    }

                    key.Append(']');
                    break;
                case JsonValue value when value.GetValueKind() == JsonValueKind.Number
                    && decimal.TryParse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number):
                    // 5, 5.0 and 5e0 are one number.
                    key.Append(number.ToString("G29", CultureInfo.InvariantCulture));
                    break;
                default:
                    key.Append(node?.ToJsonString() ?? "null");
                    break;
            }
        }
    }
}
