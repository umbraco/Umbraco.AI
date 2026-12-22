using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Default <see cref="IAIConversationShareService"/>. A thin ownership-checking layer over
/// <see cref="IAIConversationShareRepository"/>, mirroring <see cref="AIConversationService"/>'s
/// relationship to <see cref="IAIConversationRepository"/>. Ownership is verified by calling
/// <see cref="IAIConversationService.GetConversationAsync"/> rather than querying the conversation
/// repository directly, so the not-found/not-owned check is never duplicated.
/// </summary>
internal sealed class AIConversationShareService : IAIConversationShareService
{
    private readonly IAIConversationShareRepository _shareRepository;
    private readonly IAIConversationRepository _conversationRepository;
    private readonly IAIConversationService _conversationService;
    private readonly IAIConversationAccessService _accessService;
    private readonly IUserService _userService;
    private readonly ICoreScopeProvider _scopeProvider;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IEventAggregator _eventAggregator;

    public AIConversationShareService(
        IAIConversationShareRepository shareRepository,
        IAIConversationRepository conversationRepository,
        IAIConversationService conversationService,
        IAIConversationAccessService accessService,
        IUserService userService,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IEventAggregator eventAggregator,
        ICoreScopeProvider scopeProvider)
    {
        _shareRepository = shareRepository;
        _conversationRepository = conversationRepository;
        _conversationService = conversationService;
        _accessService = accessService;
        _userService = userService;
        _scopeProvider = scopeProvider;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _eventAggregator = eventAggregator;
    }

    /// <inheritdoc />
    public Task<bool> ConversationHasEverBeenSharedAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
        => _shareRepository.AnyByConversationAsync(conversationId, cancellationToken);

    /// <inheritdoc />
    public async Task<bool> UserHasActiveLiveShareAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default)
        => await _shareRepository.GetActiveShareAsync(conversationId, userKey, cancellationToken)
            is { ScopeMode: AIConversationShareScopeMode.Live };

    public async Task LeaveConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var userKey = GetRequiredActingUserKey();

        switch (await _shareRepository.LeaveAsync(conversationId, userKey, cancellationToken))
        {
            case AIConversationLeaveResult.Left:
                await PublishMembersChangedAsync(conversationId, [userKey]);
                break;
            case AIConversationLeaveResult.IsOwner:
                throw new AIConversationOwnerCannotLeaveException(conversationId);
            default:
                throw NotFound(conversationId);
        }
    }

    public async Task StopSharingConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var conversation = await GetOwnedConversationOrThrowAsync(conversationId, cancellationToken);

        var removed = await _shareRepository.RevokeAllAsync(conversationId, conversation.UserKey, cancellationToken)
            ?? throw NotFound(conversationId);

        if (removed.Count > 0)
        {
            await PublishMembersChangedAsync(conversationId, removed);
        }
    }

    public async Task<AIConversation> TransferConversationOwnerAsync(
        Guid conversationId,
        Guid newOwnerUserKey,
        bool leave,
        CancellationToken cancellationToken = default)
    {
        var oldOwnerKey = (await GetOwnedConversationOrThrowAsync(conversationId, cancellationToken)).UserKey;

        switch (await _shareRepository.TransferOwnerAsync(
                    conversationId, oldOwnerKey, newOwnerUserKey, leave, cancellationToken))
        {
            case AIConversationTransferResult.NotOwner:
                throw NotFound(conversationId);
            case AIConversationTransferResult.NotCollaborator:
                throw new AIConversationNewOwnerInvalidException(conversationId, newOwnerUserKey);
        }

        // Read before anyone is told, so a handler can't change what the caller gets back. The hand-over is
        // committed, so a client that has gone must not stop it being announced.
        var conversation = await _conversationRepository.GetByIdAsync(conversationId, CancellationToken.None)
            ?? throw NotFound(conversationId);

        await PublishMembersChangedAsync(conversationId, leave ? [oldOwnerKey] : []);

        return conversation;
    }

    public async Task<IReadOnlyList<AIConversationShare>> ShareConversationAsync(
        Guid conversationId,
        IReadOnlyList<Guid> recipientUserKeys,
        AIConversationShareScopeMode scopeMode,
        CancellationToken cancellationToken = default)
    {
        var conversation = await GetOwnedConversationOrThrowAsync(conversationId, cancellationToken);
        var sharedByUserKey = GetRequiredActingUserKey();

        if (recipientUserKeys.Any(recipientUserKey => recipientUserKey == sharedByUserKey))
        {
            throw new InvalidOperationException("Cannot share a conversation with its own owner.");
        }

        // Resolved server-side, never accepted from the caller — same posture as UserKey elsewhere in
        // this service layer. Live mode never sets a ceiling. Snapshot mode throws rather than falling
        // back to null when no message can be found to anchor to — null is exactly what a Live share's
        // cutoff looks like, so a silent fallback would widen the share instead of rejecting it.
        Guid? cutoffMessageId = scopeMode == AIConversationShareScopeMode.Snapshot
            ? await GetRequiredLastMessageIdAsync(conversationId, cancellationToken)
            : null;

        // Checked before the first write, so a bad key in the list shares with nobody.
        foreach (var recipientUserKey in recipientUserKeys)
        {
            if (await _userService.GetAsync(recipientUserKey) is null)
            {
                throw new AIConversationShareRecipientUnknownException(recipientUserKey);
            }
        }

        var messages = new EventMessages();

        foreach (var recipientUserKey in recipientUserKeys)
        {
            var share = new AIConversationShare
            {
                ConversationId = conversationId,
                SharedWithUserKey = recipientUserKey,
                SharedByUserKey = sharedByUserKey,
                ScopeMode = scopeMode,
                CutoffMessageId = cutoffMessageId,
            };

            // Null when the conversation was handed over since the ownership check above.
            var (saved, wasCreated) = await _shareRepository.SaveAsync(share, cancellationToken)
                ?? throw NotFound(conversationId);

            // Only fires for a genuinely new share, not a scope-change update to an already-active
            // one — a separate notification handler decides whether to email the recipient.
            if (wasCreated)
            {
                await PublishAfterCommitAsync(new AIConversationShareCreatedNotification(saved, conversation, messages));
            }
        }

        return await _shareRepository.GetActiveByConversationAsync(conversationId, cancellationToken);
    }

    public async Task<IReadOnlyList<AIConversationShare>> GetConversationSharesAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        await GetOwnedConversationOrThrowAsync(conversationId, cancellationToken);
        return await _shareRepository.GetActiveByConversationAsync(conversationId, cancellationToken);
    }

    public async Task RevokeConversationShareAsync(
        Guid conversationId,
        Guid recipientUserKey,
        CancellationToken cancellationToken = default)
    {
        await GetOwnedConversationOrThrowAsync(conversationId, cancellationToken);

        var revoked = await _shareRepository.RevokeAsync(conversationId, GetRequiredActingUserKey(), recipientUserKey, cancellationToken);

        // A second revoke (or one for a recipient who was never shared with) is a real failure, not
        // a silently accepted no-op.
        if (!revoked)
        {
            throw new InvalidOperationException(
                $"No active share was found for conversation '{conversationId}' and user '{recipientUserKey}'.");
        }

        await PublishMembersChangedAsync(conversationId, [recipientUserKey]);
    }

    /// <summary>
    /// Resolves the conversation's current last message id for a Snapshot cutoff. Uses the existing
    /// (ownership-checked) paged messages query rather than adding a new targeted repository method:
    /// one call for the total, a second for just the last page of one. Throws when no message can be
    /// resolved — either the conversation has no messages yet, or a concurrent regenerate emptied its
    /// tail between the two calls — rather than returning null, since null means "Live, no ceiling" in
    /// the stored data and would silently widen the share instead of rejecting it.
    /// </summary>
    private async Task<Guid> GetRequiredLastMessageIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var (_, total) = await _conversationService.GetMessagesPagedAsync(conversationId, 0, 0, cancellationToken);
        if (total == 0)
        {
            throw new AIConversationShareCutoffUnresolvableException(conversationId);
        }

        var (items, _) = await _conversationService.GetMessagesPagedAsync(
            conversationId, total - 1, 1, cancellationToken);
        if (items.Count == 0)
        {
            throw new AIConversationShareCutoffUnresolvableException(conversationId);
        }

        return items[0].Id;
    }

    private async Task<AIConversation> GetOwnedConversationOrThrowAsync(Guid id, CancellationToken cancellationToken)
    {
        var conversation = await _conversationService.GetConversationAsync(id, cancellationToken);

        // Not-found and not-owned are deliberately indistinguishable so ownership can't be probed.
        return conversation ?? throw NotFound(id);
    }

    private static InvalidOperationException NotFound(Guid conversationId)
        => new($"Conversation '{conversationId}' was not found for the acting user.");

    // Names only those with no access left: a revoked share doesn't take away access through the project.
    // Takes no cancellation token, nor does PublishAfterCommitAsync: the change is already committed, and a
    // client that disconnects must not stop others being told. A cancelled token also skips async handlers.
    private async Task PublishMembersChangedAsync(Guid conversationId, IReadOnlyList<Guid> revokedUserKeys)
    {
        var removed = new List<Guid>();
        foreach (var userKey in revokedUserKeys)
        {
            if (await _accessService.GetConversationAccessAsync(conversationId, userKey, CancellationToken.None)
                == AIConversationAccessLevel.None)
            {
                removed.Add(userKey);
            }
        }

        await PublishAfterCommitAsync(
            new AIConversationMembersChangedNotification(conversationId, removed, new EventMessages()));
    }

    // The repository has committed by the time it returns, unless the caller has a scope of its own open.
    // Then the notification waits for that scope, and is dropped if it rolls back. One limit: when the
    // caller's outermost scope is an EF Core scope, the CMS runs this just before the transaction commits.
    private async Task PublishAfterCommitAsync<TNotification>(TNotification notification)
        where TNotification : INotification
    {
        if (_scopeProvider.Context is { } scopeContext)
        {
            scopeContext.Enlist(Guid.NewGuid().ToString(), completed =>
            {
                if (completed)
                {
                    _eventAggregator.Publish(notification);
                }
            });
            return;
        }

        await _eventAggregator.PublishAsync(notification, CancellationToken.None);
    }

    private Guid GetRequiredActingUserKey()
        => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key
            ?? throw new InvalidOperationException("No acting backoffice user is available for this operation.");
}
