namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;

/// <summary>
/// API response model for a single persisted message in a conversation.
/// </summary>
public sealed class MessageResponseModel
{
    /// <summary>Unique identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Server-assigned, contiguous position within the conversation.</summary>
    public int Sequence { get; set; }

    /// <summary>The message role (e.g. "user", "assistant", "tool").</summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>The serialized message content (M.E.AI ChatMessage JSON).</summary>
    public string ContentJson { get; set; } = string.Empty;

    /// <summary>Plain-text projection of the content, when available.</summary>
    public string? ContentText { get; set; }

    /// <summary>Input token count for this message, when recorded.</summary>
    public int? InputTokens { get; set; }

    /// <summary>Output token count for this message, when recorded.</summary>
    public int? OutputTokens { get; set; }

    /// <summary>
    /// The agent that produced this message, when known. Null for non-assistant messages and for
    /// assistant messages persisted before this was tracked.
    /// </summary>
    public Guid? AgentId { get; set; }

    /// <summary>The user who sent this message. Null on anything but a user message.</summary>
    public Guid? SenderUserKey { get; set; }

    /// <summary>The sender's display name, resolved at request time.</summary>
    public string? SenderName { get; set; }

    /// <summary>
    /// The AG-UI id the sender's client gave a user message. Null on anything else: the ids of a streamed
    /// reply aren't the stored ones. <see cref="Id"/> is the stored row's own id.
    /// </summary>
    public string? AguiMessageId { get; set; }

    /// <summary>The tool calls this message asked approval for. Empty on a snapshot read.</summary>
    public IReadOnlyList<ToolApprovalResponseModel> ToolApprovals { get; set; } = [];

    /// <summary>Creation timestamp.</summary>
    public DateTime DateCreated { get; set; }
}
