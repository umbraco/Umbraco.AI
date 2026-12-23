namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// A persisted message (domain model). Content is stored M.E.AI-agnostically as strings; the
/// <c>ConversationChatHistoryProvider</c> (Phase 3) performs the <c>ChatMessage</c> ↔ <see cref="AIMessage"/>
/// mapping.
/// </summary>
public sealed class AIMessage
{
    /// <summary>Unique identifier. Stable across loads/resumes for correlation.</summary>
    public Guid Id { get; set; }

    /// <summary>Owning conversation id.</summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Ordering position within the conversation. Assigned authoritatively by the repository at store
    /// time (server-assigned sequence, interrogation B1) — any value set by a caller is ignored.
    /// </summary>
    public int Sequence { get; set; }

    /// <summary>Message role (e.g. "user", "assistant", "tool").</summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>
    /// The agent that produced this message, or null. Stamped only on <c>ChatRole.Assistant</c> messages
    /// persisted from a run — every other role (user, tool, system) always stores null. This is Copilot
    /// Workspace's source for the conversation's previous auto-selection pick (the newest assistant
    /// message's <see cref="AgentId"/>) and for showing which agent answered in a reopened chat.
    /// </summary>
    public Guid? AgentId { get; set; }

    /// <summary>
    /// The backoffice user who sent this message. Only set on <c>user</c> messages. Null on a user
    /// message saved before collaborative sharing existed, which counts as the owner's.
    /// </summary>
    public Guid? SenderUserKey { get; set; }

    /// <summary>Serialized M.E.AI <c>ChatMessage</c> JSON — the durable content record.</summary>
    public string ContentJson { get; set; } = string.Empty;

    /// <summary>Plain-text projection of the message for full-text history search (decision #2).</summary>
    public string? ContentText { get; set; }

    /// <summary>Version discriminator for the persisted <see cref="ContentJson"/> shape (interrogation C9).</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Optional input token count.</summary>
    public int? InputTokens { get; set; }

    /// <summary>Optional output token count.</summary>
    public int? OutputTokens { get; set; }

    /// <summary>
    /// Where each tool call this message asked approval for stands. Filled when a chat is read for a member or
    /// a live viewer, never stored.
    /// </summary>
    public IReadOnlyList<AIToolApproval> ToolApprovals { get; internal set; } = [];

    /// <summary>Creation timestamp.</summary>
    public DateTime DateCreated { get; set; }
}
