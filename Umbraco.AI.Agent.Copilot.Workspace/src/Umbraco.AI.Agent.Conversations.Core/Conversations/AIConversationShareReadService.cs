using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.Cms.Core.Security;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Default <see cref="IAIConversationShareReadService"/>. Precedent for injecting the internal
/// <see cref="IAIConversationRepository"/> directly from a specialized reader outside
/// <see cref="AIConversationService"/>: <c>ConversationChatHistoryProvider</c> (same assembly) already
/// does this for its own read path. Deliberately never depends on <see cref="IAIConversationService"/>
/// — that service's reads are for the owner and collaborators, which is exactly wrong for a read-only
/// recipient; the shared view and member access are two independently auditable paths.
/// </summary>
internal sealed class AIConversationShareReadService : IAIConversationShareReadService
{
    private readonly IAIConversationShareRepository _shareRepository;
    private readonly IAIConversationRepository _conversationRepository;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly AIMemoryTextRedactor _memoryTextRedactor;
    private readonly IAIConversationAccessService _accessService;

    public AIConversationShareReadService(
        IAIConversationShareRepository shareRepository,
        IAIConversationRepository conversationRepository,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        AIMemoryTextRedactor memoryTextRedactor,
        IAIConversationAccessService accessService)
    {
        _shareRepository = shareRepository;
        _conversationRepository = conversationRepository;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _memoryTextRedactor = memoryTextRedactor;
        _accessService = accessService;
    }

    public async Task<(AIConversation Conversation, IReadOnlyList<AIMessage> Messages, AIConversationShareScopeMode ScopeMode)?> GetSharedConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        var viewerUserKey = GetActingUserKeyOrNull();
        if (viewerUserKey is null)
        {
            return null;
        }

        var share = await _shareRepository.GetActiveShareAsync(conversationId, viewerUserKey.Value, cancellationToken);

        // Unfiltered by ownership — calling the repository directly (not IAIConversationService) is
        // the whole point: the acting user is the recipient, never the owner.
        var conversation = await _conversationRepository.GetByIdAsync(conversationId, cancellationToken);
        if (conversation is null)
        {
            // The conversation is gone (e.g. deleted by its owner after being shared) — the share row
            // is left dangling; treat it the same as "not found" rather than erroring.
            return null;
        }

        var projectAccess = conversation.ProjectId is { } projectId
            ? await _accessService.GetProjectAccessAsync(projectId, viewerUserKey.Value, cancellationToken)
            : AIConversationAccessLevel.None;

        // With no share on the chat, only its project opens it, and whoever has the owner's controls reads it
        // as its owner, not here.
        if (share is null
            && (projectAccess == AIConversationAccessLevel.None
                || await _conversationRepository.IsOwnerAsync(conversation, viewerUserKey.Value, cancellationToken)))
        {
            return null;
        }

        // The most either grant gives: a Snapshot cutoff only binds someone whose project gives them nothing.
        AIConversationShareScopeMode scopeMode =
            projectAccess >= AIConversationAccessLevel.Collaborator
            || share?.ScopeMode == AIConversationShareScopeMode.Collaborative
                ? AIConversationShareScopeMode.Collaborative
                : projectAccess == AIConversationAccessLevel.Viewer
                    ? AIConversationShareScopeMode.Live
                    : share!.ScopeMode;

        var messages = await _conversationRepository.GetMessagesAsync(conversationId, cancellationToken);
        if (ApplyCutoff(messages, scopeMode, share) is not { } bounded)
        {
            return null;
        }

        // Live and Snapshot alike: memory text is blanked by its state now, not at share time, so a snapshot
        // taken while a memory was held can't leak it either.
        var visible = await _memoryTextRedactor.RedactAsync(bounded, viewerUserKey.Value, conversation.UserKey, cancellationToken);
        AIStoredSenders.FillOwner(visible, conversation.UserKey);

        // A snapshot is the chat as it was, and where a request stands is news since then.
        if (scopeMode == AIConversationShareScopeMode.Snapshot)
        {
            visible = AIToolApprovals.WithoutClosures(visible);
        }
        else
        {
            AIToolApprovals.Describe(visible, conversation.UserKey);
        }

        conversation.WithUserState(
            await _conversationRepository.GetUserStateAsync(conversationId, viewerUserKey.Value, cancellationToken));
        return (conversation, visible, scopeMode);
    }

    public Task<(IReadOnlyList<AISharedConversationSummary> Items, int Total)> GetSharedConversationsPagedAsync(
        int skip,
        int take,
        string? search = null,
        CancellationToken cancellationToken = default)
        => GetSharedConversationsPagedAsync(skip, take, search, false, cancellationToken);

    public async Task<(IReadOnlyList<AISharedConversationSummary> Items, int Total)> GetSharedConversationsPagedAsync(
        int skip,
        int take,
        string? search,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var viewerUserKey = GetActingUserKeyOrNull();
        if (viewerUserKey is null)
        {
            return ([], 0);
        }

        return await _shareRepository.GetSharedWithUserPagedAsync(
            viewerUserKey.Value, skip, take, search, includeArchived, cancellationToken);
    }

    /// <summary>
    /// <see cref="AIConversationShareScopeMode.Live"/> and
    /// <see cref="AIConversationShareScopeMode.Collaborative"/> have no ceiling. A
    /// <see cref="AIConversationShareScopeMode.Snapshot"/> share returns every message whose
    /// <see cref="AIMessage.Sequence"/> is at or before the cutoff message's own sequence.
    /// <para>
    /// If the cutoff message can no longer be resolved from <paramref name="messages"/> (e.g. a
    /// regenerate's <c>TruncateAfterLastUserMessageAsync</c> deleted it), falling back to "every
    /// message that currently exists" is unsafe: the regenerate also reassigns fresh
    /// <see cref="AIMessage.Sequence"/> values starting from the surviving max, so a reply written
    /// long after the share — and anything the owner writes after that — would reuse sequence numbers
    /// that look like they belong before the (deleted) cutoff. The fallback is instead a time bound on
    /// the share's own <see cref="AIConversationShare.DateShared"/>: only messages that already existed
    /// at share time (<see cref="AIMessage.DateCreated"/> at or before <c>DateShared</c>) are returned.
    /// This still never errors, and still never reveals more than what existed when the share was
    /// made — it just stops trusting post-truncation sequence numbers to mean "before the cutoff."
    /// </para>
    /// <para>
    /// This is the deliberate opposite of the fallback at share-creation time
    /// (<see cref="AIConversationShareCutoffUnresolvableException"/>): there, an unresolvable cutoff
    /// rejects the share outright rather than risk it silently reading as Live (no ceiling at all).
    /// Here, at read time, the share already exists and must still honor its own frozen-at-sharing-time
    /// promise even once the anchor message is gone.
    /// </para>
    /// <para>
    /// Any other value with no cutoff, a Snapshot included, gives null: there is nothing to bound it
    /// by, so nothing is shown.
    /// </para>
    /// </summary>
    internal static IReadOnlyList<AIMessage>? ApplyCutoff(
        IReadOnlyList<AIMessage> messages,
        AIConversationShareScopeMode scopeMode,
        AIConversationShare? share)
    {
        if (scopeMode is AIConversationShareScopeMode.Live or AIConversationShareScopeMode.Collaborative)
        {
            return messages;
        }

        if (share?.CutoffMessageId is not { } cutoffMessageId)
        {
            return null;
        }

        var cutoff = messages.FirstOrDefault(m => m.Id == cutoffMessageId);
        if (cutoff is not null)
        {
            return messages.Where(m => m.Sequence <= cutoff.Sequence).ToList();
        }

        return messages.Where(m => m.DateCreated <= share.DateShared).ToList();
    }

    private Guid? GetActingUserKeyOrNull()
        => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key;
}
