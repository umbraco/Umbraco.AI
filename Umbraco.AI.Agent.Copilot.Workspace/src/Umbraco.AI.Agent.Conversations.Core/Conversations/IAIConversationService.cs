namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Service for conversation and message operations. All operations are scoped to the acting backoffice
/// user (resolved from the ambient backoffice security context). Writes are rejected for conversations
/// the caller does not own. "Own" means having the owner's controls: the starter of a conversation, unless it
/// is in a project they no longer collaborate on, in which case that project's owner, who can't hand it over
/// or move it out of the project. Message reads and <see cref="GetConversationForMemberAsync"/> also allow a
/// collaborator, and the list includes the chats of projects the caller takes part in. This is the
/// server-side access boundary behind the section-access authorization (F-SEC / B7).
/// </summary>
public interface IAIConversationService
{
    /// <summary>Gets a conversation the acting user owns by id, or null if missing or not owned.</summary>
    Task<AIConversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a conversation by id when the acting user owns it or takes part in it as a collaborator
    /// (through its own share or its project's), or null otherwise. For reads only: a write that needs
    /// ownership uses <see cref="GetConversationAsync"/>. A read-only (Live or Snapshot) recipient gets null here and
    /// reads through <see cref="IAIConversationShareReadService"/>.
    /// </summary>
    /// <remarks>
    /// A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it.
    /// </remarks>
    Task<AIConversation?> GetConversationForMemberAsync(Guid id, CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(GetConversationForMemberAsync)}.");

    /// <summary>
    /// Gets a paged list of the acting user's conversations, plus the conversations in projects they own or
    /// that are shared with them, newest activity first. Each says what the acting user can do with it
    /// (<see cref="AIConversation.Access"/>). A chat shared on its own with a user is not listed here.
    /// </summary>
    Task<(IReadOnlyList<AIConversation> Items, int Total)> GetConversationsPagedAsync(
        int skip,
        int take,
        Guid? projectId = null,
        string? search = null,
        bool includeArchived = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The same list as
    /// <see cref="GetConversationsPagedAsync(int, int, Guid?, string?, bool, CancellationToken)"/>, narrowed
    /// and sorted as <paramref name="query"/> says.
    /// </summary>
    /// <remarks>
    /// A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it. The default serves a query with no filter, started-by-me or order through the older
    /// list, and throws <see cref="NotSupportedException"/> otherwise.
    /// </remarks>
    Task<(IReadOnlyList<AIConversation> Items, int Total)> GetConversationsPagedAsync(
        AIConversationListQuery query,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
        => string.IsNullOrWhiteSpace(query.Filter)
           && !query.StartedByMe
           && query.OrderBy == AIConversationOrderBy.LastActivity
           && query.OrderDirection is null
            ? GetConversationsPagedAsync(
                skip, take, query.ProjectId, query.Search, query.IncludeArchived, cancellationToken)
            : throw new NotSupportedException(
                $"{GetType().Name} does not implement {nameof(GetConversationsPagedAsync)} with a query.");

    /// <summary>
    /// Returns true if the acting user started any conversation (archived included) in the given project and
    /// still collaborates on it.
    /// Used to block deletion of a project that still owns conversations.
    /// </summary>
    Task<bool> ConversationsExistInProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a conversation owned by the acting user. Putting it in a project needs collaborator access
    /// to that project. Throws when it attaches something the acting user can't use.
    /// </summary>
    Task<AIConversation> CreateConversationAsync(AIConversation conversation, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates one of the acting user's conversations (title, pin, archive, project, profile, agent,
    /// attachments). The pin is the acting user's own. An unchanged <see cref="AIConversation.IsArchived"/>
    /// keeps the archive as it is; newly set it archives for everyone, and cleared it restores for everyone and
    /// for the acting user. Moving it to another project needs collaborator access to that project. Only its starter
    /// can change its project. Throws when it adds or repoints an attachment the acting user can't use.
    /// </summary>
    Task UpdateConversationAsync(AIConversation conversation, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces a conversation's contexts and resources, for its owner or a collaborator, and returns it.
    /// Nothing else changes. A collaborator can remove or change only what they added. Nobody, the owner
    /// included, can add or repoint an attachment to something they can't use; that throws.
    /// </summary>
    /// <remarks>
    /// A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it.
    /// </remarks>
    Task<AIConversation> UpdateConversationAttachmentsAsync(
        Guid id,
        IReadOnlyList<Guid> contextIds,
        IReadOnlyList<AIAttachedResource> resources,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(UpdateConversationAttachmentsAsync)}.");

    /// <summary>
    /// Pins or unpins a conversation for the acting user alone, who needs only to be able to read it. Nothing
    /// anyone else sees changes. Throws <see cref="InvalidOperationException"/> when they can't read it.
    /// </summary>
    /// <remarks>
    /// A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it.
    /// </remarks>
    Task SetConversationPinnedAsync(Guid id, bool isPinned, CancellationToken cancellationToken = default)
        => throw new NotSupportedException($"{GetType().Name} does not implement {nameof(SetConversationPinnedAsync)}.");

    /// <summary>
    /// Archives or restores a conversation for the acting user alone, who needs only to be able to read it.
    /// Restoring doesn't undo an archive for everyone. Throws <see cref="InvalidOperationException"/> when they
    /// can't read it.
    /// </summary>
    /// <remarks>
    /// A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it.
    /// </remarks>
    Task SetConversationArchivedForMeAsync(Guid id, bool isArchived, CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(SetConversationArchivedForMeAsync)}.");

    /// <summary>
    /// Archives or restores a conversation for everyone, for whoever has the owner's controls on it. Restoring
    /// also restores it for them. Throws <see cref="InvalidOperationException"/> when the acting user can't read
    /// it, or can but doesn't have those controls.
    /// </summary>
    /// <remarks>
    /// A default interface member so existing implementers keep compiling; the built-in service
    /// overrides it.
    /// </remarks>
    Task SetConversationArchivedForEveryoneAsync(Guid id, bool isArchived, CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement {nameof(SetConversationArchivedForEveryoneAsync)}.");

    /// <summary>Deletes one of the acting user's conversations and purges its uploaded files.</summary>
    Task DeleteConversationAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a page of a conversation's messages in sequence order, for its owner or a collaborator. A
    /// collaborator doesn't get the text of a held memory they can't change. A user message saved with no
    /// sender comes back with the owner as its sender.
    /// </summary>
    Task<(IReadOnlyList<AIMessage> Items, int Total)> GetMessagesPagedAsync(
        Guid conversationId,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the text of the conversation's most recent user message, or null when it has none
    /// (owner or collaborator). Used to prompt agent auto-selection on a run that carries no inbound user
    /// message of its own.
    /// </summary>
    Task<string?> GetLastUserMessageTextAsync(Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the agent ID of the conversation's newest assistant message, or null when it has none
    /// (owner or collaborator). This is Copilot Workspace's previous pick for auto agent selection.
    /// </summary>
    /// <remarks>
    /// Added after this interface first shipped, so it has a default body to keep existing
    /// implementations compiling. The default pages backwards through
    /// <see cref="GetMessagesPagedAsync"/> (which does the access check) until it finds an
    /// assistant message. Implementations should override it with a single targeted query.
    /// </remarks>
    async Task<Guid?> GetLastAssistantAgentIdAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        const int pageSize = 50;

        var (_, total) = await GetMessagesPagedAsync(conversationId, 0, 1, cancellationToken);

        for (var end = total; end > 0; end -= pageSize)
        {
            var skip = Math.Max(0, end - pageSize);
            var (items, _) = await GetMessagesPagedAsync(conversationId, skip, end - skip, cancellationToken);

            var newestAssistant = items.LastOrDefault(
                m => string.Equals(m.Role, "assistant", StringComparison.OrdinalIgnoreCase));
            if (newestAssistant is not null)
            {
                return newestAssistant.AgentId;
            }
        }

        return null;
    }

    /// <summary>
    /// Drops everything after the conversation's last user message (ownership-checked), so the next run
    /// answers that turn afresh instead of appending a second reply. This is the server-side half of the
    /// chat's regenerate action: the client truncates its own thread to match and then runs normally, so
    /// the AG-UI stream stays untouched. Returns the number of messages removed.
    /// </summary>
    Task<int> TruncateAfterLastUserMessageAsync(Guid conversationId, CancellationToken cancellationToken = default);
}
