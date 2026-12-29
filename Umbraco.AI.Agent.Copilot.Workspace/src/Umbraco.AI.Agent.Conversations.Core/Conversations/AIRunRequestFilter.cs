using System.Text.Json;

using Microsoft.Extensions.AI;

using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.AGUI.Models;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// What a run on a persisted conversation accepts from its request: new user messages, and results for the
/// sender's own frontend tool calls that are still waiting for one. The store holds everything else, so a
/// client can't put words in the agent's mouth, give the model instructions, or answer another person's call.
/// Approval answers that hold a decision are passed on: they are rebuilt from the stored request. It also says whether there is
/// anything to reply to, as a model given a history that ends with its own reply fails.
/// </summary>
internal static class AIRunRequestFilter
{
    private const string CancelledToolCallResult = "The user cancelled this tool call.";

    /// <summary>
    /// Filters one request. <paramref name="readable"/> is <paramref name="rows"/> deserialized (see
    /// <see cref="AIStoredMessageMapper.DeserializeReadable"/>).
    /// </summary>
    /// <param name="rows">The conversation's rows in sequence order.</param>
    /// <param name="readable">The rows that could be read, each with its index.</param>
    /// <param name="ownerUserKey">Who sent the rows stored with no sender.</param>
    /// <param name="senderUserKey">Whose run this is.</param>
    /// <param name="senderIsOwner">Whether they have the owner's controls, so may redo anyone's turn.</param>
    /// <param name="isServerTool">Whether a tool name belongs to a tool that runs on the server.</param>
    /// <param name="messages">The request's messages.</param>
    /// <param name="resume">The request's resume entries.</param>
    public static AIAcceptedRunInput Accept(
        IReadOnlyList<AIMessage> rows,
        IReadOnlyList<(int Row, ChatMessage Message)> readable,
        Guid ownerUserKey,
        Guid senderUserKey,
        bool senderIsOwner,
        Func<string, bool> isServerTool,
        IEnumerable<AGUIMessage> messages,
        IReadOnlyList<AGUIResumeEntry>? resume)
    {
        var storedUserIds = new HashSet<string>(StringComparer.Ordinal);
        var calls = new Dictionary<string, StoredCall>(StringComparer.Ordinal);
        // The turns the sender's approval requests were made in, by call id.
        var askedIn = new Dictionary<string, string?>(StringComparer.Ordinal);
        string? turn = null;
        var turnSender = ownerUserKey;

        foreach (var (row, message) in readable)
        {
            if (AIStoredMessageMapper.IsFromUser(message))
            {
                turnSender = rows[row].SenderUserKey ?? ownerUserKey;
                if (message.MessageId is { Length: > 0 } id)
                {
                    turn = id;
                    storedUserIds.Add(id);
                }
            }

            foreach (var content in message.Contents)
            {
                if (content is FunctionCallContent call)
                {
                    // The call's own stamp first: whoever regenerates a turn isn't the one who sent its message.
                    calls[call.CallId] = new StoredCall(AIRunSender.Of(call) ?? turnSender, call.Name, turn, null, null);
                }
                else if (content is ToolApprovalRequestContent request
                         && (AIRunSender.Of(request) ?? turnSender) == senderUserKey)
                {
                    askedIn[request.ToolCall.CallId] = turn;
                }
                else if (content is FunctionResultContent result && calls.TryGetValue(result.CallId, out var stored))
                {
                    calls[result.CallId] = stored with { ResultRow = row, Result = result };
                }
            }
        }

        var updates = new Dictionary<int, ChatMessage>();
        var answered = new HashSet<string>(StringComparer.Ordinal);
        string? continued = null;

        // The stored call id when the answer must travel on as a message, as the call has no stored result to
        // write it over; else null.
        string? Answer(string callId, string value)
        {
            // A call the provider gave no id reaches the client under a made-up one (AGUIEventEmitter).
            if (!calls.ContainsKey(callId) && callId.StartsWith("generated-", StringComparison.Ordinal))
            {
                callId = string.Empty;
            }

            if (!calls.TryGetValue(callId, out var call)
                || call.Sender != senderUserKey
                || isServerTool(call.Name))
            {
                return null;
            }

            // Set even when the result is already in: a retry of a failed run continues the same turn.
            continued = call.Turn == turn ? null : call.Turn;

            if ((call.Result is not null && !AIResentTurnMerger.IsStandIn(call.Result)) || !answered.Add(callId))
            {
                return null;
            }

            if (call.ResultRow is not { } row)
            {
                return callId;
            }

            var current = updates.GetValueOrDefault(row) ?? readable.First(r => r.Row == row).Message;
            updates[row] = AIResentTurnMerger.WithResult(current, new FunctionResultContent(callId, value));
            return null;
        }

        var accepted = new List<AGUIMessage>();
        var hasNewUserMessage = false;
        foreach (var message in messages)
        {
            if (message.Role == AGUIMessageRole.User)
            {
                if (!storedUserIds.Contains(message.Id ?? string.Empty))
                {
                    accepted.Add(message);
                    hasNewUserMessage = true;
                }
            }
            else if (message is { Role: AGUIMessageRole.Tool, ToolCallId: { Length: > 0 } callId }
                     && Answer(callId, message.Content ?? string.Empty) is { } storedCallId)
            {
                message.ToolCallId = storedCallId;
                accepted.Add(message);
            }
        }

        var entries = new List<AGUIResumeEntry>();
        foreach (var entry in resume ?? [])
        {
            if (AGUIInterruptKind.IsApproval(entry.InterruptId))
            {
                // Only an entry with a decision answers anything. Whose request it is, is checked before this.
                if (entry is { Status: AGUIResumeStatus.Resolved, Payload: not null })
                {
                    entries.Add(entry);

                    // Answered after other people's turns, the call would otherwise follow the last of them,
                    // and the model reads it as made for that message.
                    if (AGUIInterruptKind.GetCallId(entry.InterruptId) is { } askedCallId
                        && askedIn.TryGetValue(askedCallId, out var asked))
                    {
                        continued = asked == turn ? null : asked;
                    }
                }

                continue;
            }

            var value = entry.Status == AGUIResumeStatus.Cancelled
                ? CancelledToolCallResult
                : entry.Payload is { } payload ? JsonSerializer.Serialize(payload) : null;
            if (value is not null && Answer(entry.InterruptId, value) is not null)
            {
                entries.Add(entry);
            }
        }

        // With no input of its own, a run can still reply to a turn that never got its reply. A turn that
        // did get one isn't continued, however often its result is sent.
        var hasInput = accepted.Count > 0 || entries.Count > 0 || updates.Count > 0;
        if (!hasInput && continued is not null && !IsAwaitingReply(continued))
        {
            continued = null;
        }

        return new AIAcceptedRunInput(
            accepted,
            entries.Count == 0 ? null : entries,
            updates.OrderBy(u => u.Key).Select(u => AIStoredMessageMapper.WithMessage(rows[u.Key], u.Value)).ToList(),
            // A new message from the user ends the history by itself, so nothing needs moving.
            hasNewUserMessage ? null : continued,
            hasInput || IsAwaitingReply(continued ?? turn));

        // Whether the turn the message started (the last one when null) is still waiting for this sender's
        // reply: their message with nothing after it, or the results of their own calls.
        bool IsAwaitingReply(string? userMessageId)
        {
            var start = 0;
            var end = readable.Count;
            if (userMessageId is not null)
            {
                for (var i = 0; i < readable.Count; i++)
                {
                    var (_, message) = readable[i];
                    if (message.Role != ChatRole.User || string.IsNullOrEmpty(message.MessageId))
                    {
                        continue;
                    }

                    if (message.MessageId == userMessageId)
                    {
                        start = i;
                        end = readable.Count;
                    }
                    else if (i > start && end == readable.Count)
                    {
                        end = i;
                    }
                }
            }

            if (end <= start)
            {
                return false;
            }

            var (row, last) = readable[end - 1];
            if (AIStoredMessageMapper.IsFromUser(last))
            {
                return senderIsOwner || (rows[row].SenderUserKey ?? ownerUserKey) == senderUserKey;
            }

            var results = last.Contents.OfType<FunctionResultContent>().ToList();
            return results.Count > 0 && results.All(r =>
                calls.TryGetValue(r.CallId, out var call)
                && call.Sender == senderUserKey
                && (isServerTool(call.Name) || !AIResentTurnMerger.IsStandIn(r)));
        }
    }

    private sealed record StoredCall(Guid Sender, string Name, string? Turn, int? ResultRow, FunctionResultContent? Result);
}

/// <summary>What <see cref="AIRunRequestFilter"/> lets into a run.</summary>
/// <param name="Messages">The messages to run with.</param>
/// <param name="Resume">The resume entries to run with, or null.</param>
/// <param name="RowsToUpdate">Stored rows whose stand-in tool result is replaced by the real one.</param>
/// <param name="TurnToContinue">The user message of an earlier turn this run replies to.</param>
/// <param name="HasSomethingToAnswer">False when a run would have nothing to reply to.</param>
internal sealed record AIAcceptedRunInput(
    IReadOnlyList<AGUIMessage> Messages,
    IReadOnlyList<AGUIResumeEntry>? Resume,
    IReadOnlyList<AIMessage> RowsToUpdate,
    string? TurnToContinue,
    bool HasSomethingToAnswer);
