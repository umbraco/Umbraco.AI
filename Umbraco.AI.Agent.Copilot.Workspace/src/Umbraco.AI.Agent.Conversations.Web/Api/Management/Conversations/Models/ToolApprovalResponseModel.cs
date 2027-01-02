namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;

/// <summary>A tool call that asked for approval, and where the request stands.</summary>
public sealed class ToolApprovalResponseModel
{
    /// <summary>The tool call's id.</summary>
    public string ToolCallId { get; set; } = string.Empty;

    /// <summary>"Waiting", "Approved", "Denied", "Cancelled" or "Unconfirmed" (approved, outcome not saved).</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>For a cancelled request: "NotAnswered", "SameAction" or "AccessChanged".</summary>
    public string? CancelReason { get; set; }

    /// <summary>Who asked, and so who alone can answer it while it waits.</summary>
    public Guid UserKey { get; set; }

    /// <summary>Their display name, resolved at request time.</summary>
    public string? UserName { get; set; }

    /// <summary>
    /// The tool's name, given only for a waiting request of the signed-in user. With it, this request's
    /// <see cref="Message"/> and <see cref="ConfirmPhrase"/> are complete. Null on such a request means they could
    /// not be worked out, so it must not be approved.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>What the call will do. Given whenever <see cref="Title"/> is.</summary>
    public string? Message { get; set; }

    /// <summary>
    /// The phrase to type before approving. Null with a <see cref="Title"/> means no phrase is needed; null
    /// without one means nothing is known.
    /// </summary>
    public string? ConfirmPhrase { get; set; }
}
