using Umbraco.AI.Agent.Conversations.Core.Access;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// A persisted conversation (domain model). Persistence stays M.E.AI-agnostic: messages are loaded
/// separately and carry their content as serialized strings — the <c>ConversationChatHistoryProvider</c>
/// (Phase 3) maps between these and M.E.AI <c>ChatMessage</c>s.
/// </summary>
public sealed class AIConversation
{
    /// <summary>Unique identifier (also used as the AG-UI threadId).</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Optional owning project id — an opaque grouping reference. Conversations carry this id but do not
    /// depend on the project's internals; resolving a project's contents is the host's responsibility.
    /// </summary>
    public Guid? ProjectId { get; set; }

    /// <summary>Display title (auto-generated from the first exchange when empty).</summary>
    public string? Title { get; set; }

    /// <summary>The key (GUID) of the owning backoffice user.</summary>
    public Guid UserKey { get; set; }

    /// <summary>The agent id or alias this conversation runs (null when using "Auto").</summary>
    public string? AgentIdOrAlias { get; set; }

    /// <summary>Optional profile id override.</summary>
    public Guid? ProfileId { get; set; }

    /// <summary>
    /// Referenced <c>AIContext</c> ids attached to <em>this conversation only</em> (the "attach a
    /// context" mechanism at conversation scope). These stack on top of the owning project's contexts
    /// at run time — they do not replace them.
    /// </summary>
    public IList<Guid> ContextIds { get; set; } = [];

    /// <summary>
    /// Who attached each of <see cref="ContextIds"/>, keyed by context id. Maintained from the acting
    /// user, never taken from a caller's request. A context id with no entry counts as the owner's; an
    /// entry for an id not in <see cref="ContextIds"/> is ignored.
    /// </summary>
    public IDictionary<Guid, Guid> ContextAddedBy { get; set; } = new Dictionary<Guid, Guid>();

    /// <summary>
    /// Resources attached to <em>this conversation only</em> (the "attach a direct resource"
    /// mechanism at conversation scope). These stack on top of the owning project's resources at run
    /// time — they do not replace them.
    /// </summary>
    public IList<AIAttachedResource> Resources { get; set; } = [];

    /// <summary>
    /// Whether the acting user pinned the conversation. Pins are personal: nobody else sees them.
    /// </summary>
    public bool IsPinned { get; set; }

    /// <summary>
    /// Whether the conversation is archived for the acting user: for everyone
    /// (<see cref="IsArchivedForEveryone"/>) or only for them.
    /// </summary>
    public bool IsArchived { get; set; }

    /// <summary>
    /// Whether the conversation is archived for everyone, which only its owner can undo. Server-computed; never
    /// taken from a caller.
    /// </summary>
    public bool IsArchivedForEveryone { get; set; }

    /// <summary>
    /// Whether at least one active (non-revoked) share exists for this conversation. Read-only and
    /// server-computed, by the reads that return a conversation; never set by a caller, the same posture as
    /// <see cref="UserKey"/>.
    /// </summary>
    public bool HasActiveShares { get; set; }

    /// <summary>
    /// What the acting user can do with this conversation. Server-computed by the reads and writes that return
    /// a conversation, never stored or taken from a caller; <see cref="AIConversationAccessLevel.None"/>
    /// otherwise.
    /// </summary>
    public AIConversationAccessLevel Access { get; set; }

    /// <summary>
    /// Whether the acting user has the owner's controls only because the person who owns this conversation is
    /// no longer on its project. Such a user can't hand it over or move it out of the project. Server-computed,
    /// like <see cref="Access"/>.
    /// </summary>
    public bool IsStandingIn { get; set; }

    /// <summary>
    /// Set on an update that says nothing about the archive: <see cref="IsArchived"/> is then ignored, and the
    /// stored archive stays as it is at the moment of the write.
    /// </summary>
    internal bool KeepsStoredArchive { get; set; }

    /// <summary>Whether the acting user has no access to the conversation's project, so isn't told it.</summary>
    internal bool HidesProject { get; set; }

    /// <summary>Creation timestamp.</summary>
    public DateTime DateCreated { get; set; }

    /// <summary>Last modification timestamp.</summary>
    public DateTime DateModified { get; set; }

    /// <summary>Timestamp of the most recent message.</summary>
    public DateTime? LastMessageAt { get; set; }

    /// <summary>Optimistic-concurrency token for the concurrent-append reconcile.</summary>
    public int Version { get; set; } = 1;
}
