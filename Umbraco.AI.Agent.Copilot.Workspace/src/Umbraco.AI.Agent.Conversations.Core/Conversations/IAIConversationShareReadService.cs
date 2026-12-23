namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Recipient-side read operations for conversations shared with the acting user. A deliberately
/// separate code path from <see cref="IAIConversationService"/>'s owner-gated reads — that interface's
/// <see cref="IAIConversationService.GetConversationAsync"/>/<see cref="IAIConversationService.GetMessagesPagedAsync"/>
/// return null/empty for anyone who isn't the conversation's owner, which is exactly wrong for a
/// recipient. Every method here resolves access through
/// <see cref="IAIConversationShareRepository"/>'s active-share lookup instead of conversation
/// ownership, and never calls into <see cref="IAIConversationService"/> at all — shared access and
/// owned access are two independently auditable paths, not one path with a widened equality check.
/// </summary>
public interface IAIConversationShareReadService
{
    /// <summary>
    /// Gets the conversation and its visible messages for the acting user, when an active share on the
    /// conversation or on its project reaches them, or <c>null</c> otherwise, including when there is no acting
    /// user. The returned <see cref="AIConversationShareScopeMode"/> is the most any of those grants gives:
    /// <see cref="AIConversationShareScopeMode.Collaborative"/> for a collaborator,
    /// <see cref="AIConversationShareScopeMode.Live"/> for a read-only reader who sees new messages, and
    /// <see cref="AIConversationShareScopeMode.Snapshot"/> only when a Snapshot share is all they have. Then
    /// only messages up to the share's cutoff are returned; if the cutoff message can no longer be found, only
    /// messages that existed when the share was made. Attachments
    /// (<see cref="AIConversation.Resources"/>/<see cref="AIConversation.ContextIds"/>) are returned as the
    /// owner sees them. Every user message carries its sender. A held memory the reader can't change is
    /// returned without its text.
    /// </summary>
    Task<(AIConversation Conversation, IReadOnlyList<AIMessage> Messages, AIConversationShareScopeMode ScopeMode)?> GetSharedConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a paged list of conversations actively shared with the acting user — the recipient's own
    /// "shared with me" list — optionally filtered by <paramref name="search"/> (title only, see
    /// <see cref="IAIConversationShareRepository.GetSharedWithUserPagedAsync"/>). There is no ownership
    /// check to apply: every result is, by definition, a conversation shared <em>with</em> the acting
    /// user. Returns an empty page when there is no acting user. Conversations archived for everyone, or by the
    /// acting user for themselves, are left out.
    /// </summary>
    Task<(IReadOnlyList<AISharedConversationSummary> Items, int Total)> GetSharedConversationsPagedAsync(
        int skip,
        int take,
        string? search = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The same list as
    /// <see cref="GetSharedConversationsPagedAsync(int, int, string?, CancellationToken)"/>, with the archived
    /// conversations too when <paramref name="includeArchived"/> says so.
    /// </summary>
    /// <remarks>
    /// A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it. The default serves <c>includeArchived: false</c> through the older list, and throws
    /// <see cref="NotSupportedException"/> otherwise.
    /// </remarks>
    Task<(IReadOnlyList<AISharedConversationSummary> Items, int Total)> GetSharedConversationsPagedAsync(
        int skip,
        int take,
        string? search,
        bool includeArchived,
        CancellationToken cancellationToken)
        => !includeArchived
            ? GetSharedConversationsPagedAsync(skip, take, search, cancellationToken)
            : throw new NotSupportedException(
                $"{GetType().Name} does not implement {nameof(GetSharedConversationsPagedAsync)} with archived conversations.");
}
