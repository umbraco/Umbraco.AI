using Umbraco.AI.Agent.Conversations.Core.Access;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Repository for conversation and message persistence. Internal implementation detail — external
/// callers go through the service layer; the <c>ConversationChatHistoryProvider</c> (same assembly)
/// uses it directly as the persistence bridge.
/// </summary>
internal interface IAIConversationRepository
{
    // --- Conversations ---

    /// <summary>Gets a conversation by id, or null.</summary>
    Task<AIConversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether the user has the owner's controls on a conversation in a project: its starter while they own
    /// the project or are an active collaborator on it, otherwise the project's owner. Ask through
    /// <c>IsOwnerAsync</c>, which also covers a conversation outside a project.
    /// </summary>
    Task<bool> IsProjectConversationOwnerAsync(
        Guid projectId,
        Guid starterUserKey,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a paged list of the conversations a user takes part in, newest activity first: their own outside
    /// a project, and every one in projects they own or are shared on. Each comes back with what the user can do
    /// with it (<see cref="AIConversation.Access"/>). <paramref name="query"/> narrows and sorts the list;
    /// without one it holds every unarchived conversation. Ties are broken so that pages never overlap.
    /// </summary>
    Task<(IReadOnlyList<AIConversation> Items, int Total)> GetPagedAsync(
        Guid userKey,
        int skip,
        int take,
        AIConversationListQuery? query = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns true if the user started any conversation (archived included) in the given project and still
    /// collaborates on it. Used to block deletion of a project that still owns conversations.
    /// </summary>
    Task<bool> ExistsByProjectAsync(Guid userKey, Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a conversation. When it is in a project, its owner must still be able to take part in that
    /// project at the time of the write, or <c>AIProjectUnavailableException</c> is thrown.
    /// </summary>
    Task<AIConversation> CreateAsync(AIConversation conversation, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates a conversation's metadata and attachments for the user with the owner's controls on it, or
    /// throws <see cref="InvalidOperationException"/> when <paramref name="actingUserKey"/> doesn't have them
    /// at the time of the write, and <c>AIConversationMoveForbiddenException</c> when someone other than the
    /// starter changes its project. <paramref name="reconcile"/> is given the stored
    /// conversation inside the write scope and may change <paramref name="conversation"/> or throw, so a
    /// rule about what is stored can't be overtaken by another write. Does nothing if it no longer exists.
    /// A move into a project is re-checked the same way as in <see cref="CreateAsync"/>.
    /// <para>
    /// <see cref="AIConversation.IsPinned"/> is the acting user's own pin. <see cref="AIConversation.IsArchived"/>
    /// is compared with what they see now: the same changes nothing, newly archived archives for everyone, and
    /// no longer archived restores it for everyone and for them. When only their own pin or archive changed,
    /// the conversation's version and dates are left alone.
    /// </para>
    /// </summary>
    Task UpdateAsync(
        AIConversation conversation,
        Guid actingUserKey,
        Action<AIConversation> reconcile,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates only a conversation's contexts and resources. <paramref name="apply"/> is given the stored
    /// conversation inside the write scope; only the context ids, their contributors and the resources it
    /// leaves on it are saved, and it is told whether the user has the owner's controls. Returns it, or null,
    /// writing nothing, if it no longer exists or <paramref name="actingUserKey"/> has by then neither those
    /// controls nor collaborator access.
    /// </summary>
    Task<AIConversation?> UpdateAttachmentsAsync(
        Guid id,
        Guid actingUserKey,
        Action<AIConversation, bool> apply,
        CancellationToken cancellationToken = default);

    /// <summary>Gets what the user pinned and archived for themselves on a conversation, or null.</summary>
    Task<AIConversationUserState?> GetUserStateAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pins or archives a conversation for one user, changing only what is given. The conversation itself, its
    /// version and dates included, is left alone. Does nothing when it no longer exists. Access is the caller's
    /// to check: a row for someone without access is ignored by every read.
    /// </summary>
    Task SetUserStateAsync(
        Guid conversationId,
        Guid userKey,
        bool? isPinned = null,
        bool? isArchived = null,
        CancellationToken cancellationToken = default);

    /// <summary>Removes everything a user pinned or archived for themselves.</summary>
    Task DeleteUserStatesAsync(Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Archives or restores a conversation for everyone. Restoring also restores it for
    /// <paramref name="actingUserKey"/> themselves. Returns false, changing nothing, when it no longer exists or
    /// they don't have the owner's controls on it at the time of the write.
    /// </summary>
    Task<bool> SetArchivedForEveryoneAsync(
        Guid conversationId,
        Guid actingUserKey,
        bool isArchived,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a conversation (cascades to its messages). Returns false, deleting nothing, when it no longer
    /// exists or <paramref name="actingUserKey"/> doesn't have the owner's controls on it.
    /// </summary>
    Task<bool> DeleteAsync(Guid id, Guid actingUserKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the conversation's persisted MAF session-state blob (see <c>AIConversationEntity.SessionStateJson</c>),
    /// or null when the conversation doesn't exist or has never run. Deliberately separate from
    /// <see cref="GetByIdAsync"/>/<see cref="UpdateAsync"/>: it is an execution detail read/written every
    /// run, not part of the <see cref="AIConversation"/> domain model shown through the conversation API.
    /// </summary>
    Task<string?> GetSessionStateJsonAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the conversation's session-state blob with what <paramref name="update"/> makes of the stored
    /// one and the chat's owner, in one transaction. Does nothing when the conversation is gone.
    /// </summary>
    Task UpdateSessionStateJsonAsync(Guid id, Func<string?, Guid, string?> update, CancellationToken cancellationToken = default);

    // --- Messages ---

    /// <summary>Loads all messages for a conversation in sequence order.</summary>
    Task<IReadOnlyList<AIMessage>> GetMessagesAsync(Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the plain-text of the conversation's most recent user message, or null when it has none.
    /// Used to prompt agent auto-selection on a run that carries no inbound user message of its own
    /// (a regenerate re-runs the stored turn).
    /// </summary>
    Task<string?> GetLastUserMessageTextAsync(Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the <see cref="AIMessage.AgentId"/> of the conversation's newest assistant message, or null
    /// when it has none (a new conversation, or only legacy rows with no agent ID attributed). This is
    /// Copilot Workspace's previous pick for auto agent selection.
    /// </summary>
    Task<Guid?> GetLastAssistantAgentIdAsync(Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>Loads a page of messages for a conversation in sequence order.</summary>
    Task<(IReadOnlyList<AIMessage> Items, int Total)> GetMessagesPagedAsync(
        Guid conversationId,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Appends new messages to a conversation. The repository assigns each message an authoritative,
    /// contiguous <see cref="AIMessage.Sequence"/> server-side and retries on a unique-key conflict from
    /// a concurrent writer (interrogation B1), so a streamed response is never lost. Updates the
    /// conversation's <c>LastMessageAt</c> and bumps its <c>Version</c>. Throws <see cref="ArgumentException"/>,
    /// saving nothing, when a user message has no <see cref="AIMessage.SenderUserKey"/>.
    /// </summary>
    Task AddMessagesAsync(Guid conversationId, IReadOnlyList<AIMessage> messages, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks approval requests of a conversation closed, by request id. A request already closed keeps its mark.
    /// Returns the ids that were still open.
    /// </summary>
    Task<IReadOnlyCollection<string>> CloseApprovalRequestsAsync(
        Guid conversationId,
        IReadOnlyDictionary<string, AIToolApprovalClosure> closures,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The approval requests in a conversation that are still waiting for an answer. A conversation with no
    /// requests costs one query that reads no rows.
    /// </summary>
    Task<IReadOnlyCollection<AIOpenApproval>> GetOpenApprovalsAsync(Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>Closes every open approval request a user is waiting to answer, in any conversation.</summary>
    Task CloseApprovalRequestsOfUserAsync(Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes all messages at or after <paramref name="fromSequence"/> — used to reconcile a
    /// regenerate/edit (the server-owned <c>onTruncate</c> path).
    /// </summary>
    Task DeleteMessagesFromAsync(Guid conversationId, int fromSequence, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes everything after the conversation's last user message — the trailing assistant/tool block
    /// of the most recent turn — and returns how many messages were removed. This is the regenerate
    /// truncation: the cutoff is derived server-side because the client cannot address stored rows (its
    /// display projection drops tool/system messages, and messages created live in a run carry
    /// client-side ids that were never persisted). The last user message is the last one a person sent: an
    /// approval answer goes with the turn it answers, so the tool runs again only on a new approval. A
    /// conversation with no user message is left untouched.
    /// Throws <see cref="InvalidOperationException"/> when the conversation is gone or
    /// <paramref name="actingUserKey"/> doesn't have the owner's controls on it.
    /// </summary>
    Task<int> DeleteMessagesAfterLastUserMessageAsync(
        Guid conversationId,
        Guid actingUserKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Rewrites stored messages in one transaction: each message in <paramref name="updates"/> has its
    /// <see cref="AIMessage.ContentJson"/> and <see cref="AIMessage.ContentText"/> replaced (matched by
    /// <see cref="AIMessage.Id"/>; <see cref="AIMessage.Sequence"/>, <see cref="AIMessage.DateCreated"/> and the
    /// token counts are kept), and every id in <paramref name="deleteIds"/> is deleted. Ids that don't belong
    /// to <paramref name="conversationId"/> are ignored, so a rewrite can never touch another conversation.
    /// Deleting leaves gaps in <see cref="AIMessage.Sequence"/>, which is safe: callers only compare and order by it.
    /// If any part fails, nothing is saved.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="updates"/> holds the same message id more than once.</exception>
    Task RewriteMessagesAsync(
        Guid conversationId,
        IReadOnlyList<AIMessage> updates,
        IReadOnlyList<Guid> deleteIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads in one query what decides a user's access to someone else's conversation, or a conversation in a
    /// project. Null when the conversation doesn't exist.
    /// </summary>
    Task<AIConversationAccessFacts?> GetAccessFactsAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets who sent the conversation's last user message: its stored sender, else the conversation's owner.
    /// Null when it has no user message. Approval answers aren't counted as user messages.
    /// </summary>
    Task<Guid?> GetLastUserMessageSenderAsync(Guid conversationId, CancellationToken cancellationToken = default);
}
