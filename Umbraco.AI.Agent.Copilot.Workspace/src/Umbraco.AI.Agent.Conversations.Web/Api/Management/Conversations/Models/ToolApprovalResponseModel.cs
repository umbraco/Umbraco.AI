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
}
