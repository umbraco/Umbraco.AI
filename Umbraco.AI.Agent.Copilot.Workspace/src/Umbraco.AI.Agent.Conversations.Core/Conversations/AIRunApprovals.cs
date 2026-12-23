using Microsoft.Extensions.AI;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// The approval requests that were open when a run started, and what the run closes when it starts a tool that
/// needs approval: the request it is approving, and any other request for the same action, so that no approval
/// given afterwards runs it again. The run holds the chat's lock, so no request is added meanwhile.
/// </summary>
internal sealed class AIRunApprovals
{
    private readonly List<ToolApprovalRequestContent> _unanswered;
    private readonly List<ToolApprovalRequestContent> _open;
    private readonly HashSet<string> _approved;
    private readonly HashSet<string> _answered;

    /// <param name="history">The chat's stored messages, as read at the start of the run.</param>
    /// <param name="runMessages">The messages the run was given, which hold the answers it brings.</param>
    public AIRunApprovals(IReadOnlyList<ChatMessage> history, IReadOnlyList<ChatMessage> runMessages)
    {
        var answers = runMessages.SelectMany(m => m.Contents).OfType<ToolApprovalResponseContent>().ToList();
        _answered = answers.Select(a => a.RequestId).ToHashSet(StringComparer.Ordinal);
        _approved = answers.Where(a => a.Approved).Select(a => a.RequestId).ToHashSet(StringComparer.Ordinal);

        var stored = history.SelectMany(m => m.Contents).ToList();
        var closed = stored.OfType<ToolApprovalResponseContent>().Select(r => r.RequestId).ToHashSet(StringComparer.Ordinal);
        _unanswered = stored.OfType<ToolApprovalRequestContent>()
            .Where(r => !closed.Contains(r.RequestId))
            .ToList();
        _open = _unanswered.Where(r => AIToolApprovals.ClosureOf(r) is null).ToList();

        var open = _open.Select(r => r.RequestId).ToHashSet(StringComparer.Ordinal);
        var denials = new Dictionary<string, AIToolApprovalClosure>(StringComparer.Ordinal);
        foreach (var denial in answers.Where(a => !a.Approved && open.Contains(a.RequestId)))
        {
            denials[denial.RequestId] = AIToolApprovals.ClosureFor(denial);
        }

        Denials = denials;
    }

    /// <summary>
    /// What the run's denials close, by request id. Marked on the request too, so that redoing the turn that
    /// holds the answer doesn't ask again.
    /// </summary>
    public IReadOnlyDictionary<string, AIToolApprovalClosure> Denials { get; }

    /// <summary>What starting <paramref name="call"/> closes, by request id.</summary>
    public IReadOnlyDictionary<string, AIToolApprovalClosure> ClosedBy(FunctionCallContent call)
    {
        var action = AIToolApprovals.ActionKey(call);
        var closures = new Dictionary<string, AIToolApprovalClosure>(StringComparer.Ordinal);

        // Even one closed since it was approved: the store then says it was not open, and the tool is not run.
        foreach (var request in _unanswered)
        {
            if (_approved.Contains(request.RequestId) && request.ToolCall.CallId == call.CallId)
            {
                closures[request.RequestId] = AIToolApprovalClosure.Started;
            }
        }

        foreach (var request in _open)
        {
            // One the run answers itself has its own approval, or is being denied.
            if (!_answered.Contains(request.RequestId)
                && request.ToolCall is FunctionCallContent asked
                && AIToolApprovals.ActionKey(asked) == action)
            {
                closures[request.RequestId] = AIToolApprovalClosure.SameAction;
            }
        }

        return closures;
    }
}
