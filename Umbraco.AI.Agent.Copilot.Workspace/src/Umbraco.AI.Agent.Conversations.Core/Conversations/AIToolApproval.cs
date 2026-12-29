using Microsoft.Extensions.AI;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>Where one tool call's approval request stands.</summary>
public enum AIToolApprovalStatus
{
    /// <summary>Waiting for the person who asked to approve or deny it.</summary>
    Waiting,

    /// <summary>Approved.</summary>
    Approved,

    /// <summary>Denied by the person who asked.</summary>
    Denied,

    /// <summary>Closed without them answering it; see <see cref="AIToolApproval.CancelReason"/>.</summary>
    Cancelled,

    /// <summary>Approved, or started, but what happened was not saved.</summary>
    Unconfirmed,
}

/// <summary>Why an approval request was cancelled.</summary>
public enum AIToolApprovalCancelReason
{
    /// <summary>The person who asked sent something else instead of answering.</summary>
    NotAnswered,

    /// <summary>The same action was started after it was asked for.</summary>
    SameAction,

    /// <summary>The person who asked lost their place in the chat, or handed it over.</summary>
    AccessChanged,
}

/// <summary>A tool call that asked for approval, as a reader of the chat is told of it.</summary>
public sealed class AIToolApproval
{
    /// <summary>The tool call's id.</summary>
    public string ToolCallId { get; init; } = string.Empty;

    /// <summary>Where the request stands.</summary>
    public AIToolApprovalStatus Status { get; init; }

    /// <summary>Why it was cancelled, or null.</summary>
    public AIToolApprovalCancelReason? CancelReason { get; init; }

    /// <summary>Who asked, and so who alone can answer it while it waits.</summary>
    public Guid UserKey { get; init; }

    /// <summary>The call that asked, as the reader is shown it.</summary>
    internal FunctionCallContent? Call { get; init; }
}
