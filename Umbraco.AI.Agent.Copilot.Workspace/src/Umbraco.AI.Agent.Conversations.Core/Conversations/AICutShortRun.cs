using Microsoft.Extensions.AI;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Turns what a stopped or failed run got through into history a model accepts on the next turn: no half
/// thoughts or blank text, and a result for every tool call: the one it finished with, a rejection for one the
/// user denied, or else "Aborted". An approval the run asked for is left open.
/// </summary>
internal static class AICutShortRun
{
    internal const string AbortedResult = "Aborted";

    /// <param name="request">The messages the run was given, after filtering.</param>
    /// <param name="response">What the model and its tools produced before the run ended.</param>
    /// <param name="finished">The tool calls that finished, whether or not the run got to report them.</param>
    /// <param name="keepReplyText">False when output guardrails apply, which may not have judged the reply.</param>
    public static (List<ChatMessage> Request, List<ChatMessage> Response) ToHistory(
        IReadOnlyList<ChatMessage> request,
        IEnumerable<ChatMessage> response,
        IEnumerable<AIFinishedCall> finished,
        bool keepReplyText)
    {
        var replies = response
            .Select(m => Clean(m, keepReplyText))
            .OfType<ChatMessage>()
            .ToList();

        AddAnsweredCalls(request, replies);
        AnswerOpenCalls(request, replies, finished.ToList());

        return (request.Select(KeepApprovalsReadable).ToList(), replies);
    }

    private static ChatMessage? Clean(ChatMessage message, bool keepReplyText)
    {
        var contents = message.Contents
            .Where(c => c switch
            {
                FunctionCallContent or FunctionResultContent or ToolApprovalRequestContent => true,
                TextContent text => keepReplyText && !string.IsNullOrWhiteSpace(text.Text),
                // A thought is signed once it is complete; a provider rejects half of one.
                TextReasoningContent thought => keepReplyText && !string.IsNullOrEmpty(thought.ProtectedData),
                DataContent or UriContent => keepReplyText,
                _ => false,
            })
            .ToList();

        // Nor does it accept a turn that ends on a thought.
        while (contents.Count > 0 && contents[^1] is TextReasoningContent)
        {
            contents.RemoveAt(contents.Count - 1);
        }

        return contents.Count == 0 ? null : AIStoredMessageMapper.WithContents(message, contents);
    }

    // The tool loop marks the call inside an answer as done while it runs. Stored like that, next to a request
    // that isn't marked, it would no longer count as the answer and the next run would fail.
    private static ChatMessage KeepApprovalsReadable(ChatMessage message)
    {
        if (!message.Contents.Any(c => c is ToolApprovalResponseContent { ToolCall: FunctionCallContent { InformationalOnly: true } }))
        {
            return message;
        }

        var contents = message.Contents
            .Select(c => c is ToolApprovalResponseContent { ToolCall: FunctionCallContent { InformationalOnly: true } call } answer
                ? new ToolApprovalResponseContent(
                    answer.RequestId,
                    answer.Approved,
                    new FunctionCallContent(call.CallId, call.Name, call.Arguments)
                    {
                        AdditionalProperties = call.AdditionalProperties,
                    })
                {
                    Reason = answer.Reason,
                    AdditionalProperties = answer.AdditionalProperties,
                }
                : c)
            .ToList();

        return AIStoredMessageMapper.WithContents(message, contents);
    }

    // An answered call whose run ended before it reported anything is still recorded as made: left as an answer
    // with no call, the next run would carry out an approved one.
    private static void AddAnsweredCalls(IReadOnlyList<ChatMessage> request, List<ChatMessage> replies)
    {
        var made = replies.SelectMany(m => m.Contents).OfType<FunctionCallContent>()
            .Select(c => c.CallId)
            .ToHashSet(StringComparer.Ordinal);

        var missing = request.SelectMany(m => m.Contents).OfType<ToolApprovalResponseContent>()
            .Select(r => r.ToolCall)
            .OfType<FunctionCallContent>()
            .Where(c => !made.Contains(c.CallId))
            .Cast<AIContent>()
            .ToList();

        if (missing.Count > 0)
        {
            replies.Insert(0, new ChatMessage(ChatRole.Assistant, missing));
        }
    }

    // Results follow their calls directly, which some providers require.
    private static void AnswerOpenCalls(
        IReadOnlyList<ChatMessage> request,
        List<ChatMessage> replies,
        List<AIFinishedCall> finished)
    {
        var answered = request.Concat(replies).SelectMany(m => m.Contents).OfType<FunctionResultContent>()
            .Select(r => r.CallId)
            .ToHashSet(StringComparer.Ordinal);

        for (var i = 0; i < replies.Count; i++)
        {
            var open = replies[i].Contents.OfType<FunctionCallContent>()
                .Where(c => !answered.Contains(c.CallId))
                .Select(c => (AIContent)new FunctionResultContent(c.CallId, ResultOf(c, request, finished)))
                .ToList();

            if (open.Count == 0)
            {
                continue;
            }

            var after = i + 1;
            while (after < replies.Count && replies[after].Role == ChatRole.Tool)
            {
                after++;
            }

            replies.Insert(after, new ChatMessage(ChatRole.Tool, open));
        }
    }

    private static object? ResultOf(FunctionCallContent call, IReadOnlyList<ChatMessage> request, List<AIFinishedCall> finished)
    {
        var index = finished.FindIndex(f => ReferenceEquals(f.Call, call));

        // A rebuilt call is another object. Some providers give no id, which then says nothing.
        if (index < 0 && !string.IsNullOrEmpty(call.CallId))
        {
            index = finished.FindIndex(f => f.Call.CallId == call.CallId);
        }

        if (index >= 0)
        {
            var result = finished[index].Result;
            finished.RemoveAt(index);
            return result;
        }

        var denial = request.SelectMany(m => m.Contents).OfType<ToolApprovalResponseContent>()
            .FirstOrDefault(r => !r.Approved && r.ToolCall.CallId == call.CallId);

        // The tool loop's own wording for a denied call.
        return denial is null ? AbortedResult
            : string.IsNullOrWhiteSpace(denial.Reason) ? "Tool call invocation rejected."
            : $"Tool call invocation rejected. {denial.Reason}";
    }
}
