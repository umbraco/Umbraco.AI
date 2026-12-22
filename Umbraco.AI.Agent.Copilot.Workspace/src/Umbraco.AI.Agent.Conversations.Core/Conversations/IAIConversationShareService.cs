namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Owner-side operations for sharing one of the acting user's own conversations with other backoffice
/// users. A separate interface from <see cref="IAIConversationService"/> — not an addition to it —
/// because that interface is public and adding new abstract members to it would be a breaking change
/// for existing implementers, and there is no sensible default-interface-method body for "share a
/// conversation" (unlike <see cref="IAIConversationService.GetLastAssistantAgentIdAsync"/>'s existing
/// fallback). Every method here enforces the same ownership boundary as the write side of
/// <see cref="IAIConversationService"/>: not-found and not-owned are deliberately indistinguishable, so
/// ownership can't be probed.
/// </summary>
public interface IAIConversationShareService
{
    /// <summary>
    /// Creates or updates an active share for each of <paramref name="recipientUserKeys"/> on one of
    /// the acting user's own conversations — idempotent: a recipient who already has an active share
    /// has their <paramref name="scopeMode"/> updated in place rather than getting a duplicate row.
    /// For <see cref="AIConversationShareScopeMode.Snapshot"/>, the cutoff message is always resolved
    /// server-side to the conversation's current last message — never accepted from the caller. For
    /// <see cref="AIConversationShareScopeMode.Live"/>, no cutoff is set. Returns the resulting list of
    /// active shares for the conversation.
    /// </summary>
    Task<IReadOnlyList<AIConversationShare>> ShareConversationAsync(
        Guid conversationId,
        IReadOnlyList<Guid> recipientUserKeys,
        AIConversationShareScopeMode scopeMode,
        CancellationToken cancellationToken = default);

    /// <summary>Gets the active (non-revoked) shares of a conversation the acting user owns or collaborates on.</summary>
    Task<IReadOnlyList<AIConversationShare>> GetConversationSharesAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes the active share for one recipient on one of the acting user's own conversations.
    /// Throws if there is no active share for that recipient — a second revoke is a real failure, not
    /// silently accepted.
    /// </summary>
    Task RevokeConversationShareAsync(
        Guid conversationId,
        Guid recipientUserKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the acting user from a conversation shared with them, revoking their share. The owner can't
    /// leave: they use <see cref="TransferConversationOwnerAsync"/>. Throws if the acting user has no active
    /// share. A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it.
    /// </summary>
    Task LeaveConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(LeaveConversationAsync)}.");

    /// <summary>
    /// Revokes every share of one of the acting user's own conversations. The owner stays. Does nothing when
    /// there is nothing to revoke. A default interface member so existing implementers keep compiling; the
    /// built-in service overrides it.
    /// </summary>
    Task StopSharingConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(StopSharingConversationAsync)}.");

    /// <summary>
    /// Makes an active collaborator the owner of one of the acting user's own conversations and returns it.
    /// The old owner stays as a collaborator, or leaves when <paramref name="leave"/> is true. Messages and
    /// attachments with no recorded user stay attributed to the old owner. A default interface member so
    /// existing implementers keep compiling; the built-in service overrides it.
    /// </summary>
    Task<AIConversation> TransferConversationOwnerAsync(
        Guid conversationId,
        Guid newOwnerUserKey,
        bool leave,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(TransferConversationOwnerAsync)}.");

    /// <summary>
    /// Whether the conversation has ever been shared with anyone, counting revoked shares: once shared,
    /// always shared. This is a system-use check (for example a memory space resolver running in an
    /// agent run), so unlike the owner-side methods it performs <b>no ownership check</b> and doesn't
    /// need a backoffice user. Returns <c>false</c> for a conversation that was never shared or doesn't
    /// exist. A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it.
    /// </summary>
    Task<bool> ConversationHasEverBeenSharedAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(ConversationHasEverBeenSharedAsync)}.");

    /// <summary>
    /// Whether <paramref name="userKey"/> has an active (non-revoked) <see cref="AIConversationShareScopeMode.Live"/>
    /// share on the conversation. A system-use check (for example a memory space resolver answering access for
    /// a given user), so it performs <b>no ownership check</b>, doesn't use the acting user and loads no messages.
    /// Snapshot and revoked shares, and a user with no share, return <c>false</c>. A default interface member so
    /// existing implementers keep compiling; the built-in service overrides it.
    /// </summary>
    Task<bool> UserHasActiveLiveShareAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(UserHasActiveLiveShareAsync)}.");
}
