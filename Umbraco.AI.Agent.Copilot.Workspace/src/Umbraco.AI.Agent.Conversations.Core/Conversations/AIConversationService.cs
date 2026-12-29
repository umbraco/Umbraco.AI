using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Default <see cref="IAIConversationService"/>. Enforces per-user access on top of the repository
/// and purges a conversation's uploaded files (keyed by conversation id, per the
/// <c>threadId := conversationId</c> scheme) when it is deleted.
/// </summary>
internal sealed class AIConversationService : IAIConversationService
{
    private readonly IAIConversationRepository _repository;
    private readonly IAIFileStore _fileStore;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IEventAggregator _eventAggregator;
    private readonly AIRepeatedTurnRepairer _repeatedTurnRepairer;
    private readonly IAIConversationAccessService _accessService;
    private readonly AIMemoryTextRedactor _memoryTextRedactor;
    private readonly AIAttachmentAccessGuard _attachmentGuard;
    private readonly IAIConversationRunLock _runLock;
    private readonly ICoreScopeProvider _scopeProvider;

    public AIConversationService(
        IAIConversationRepository repository,
        IAIFileStore fileStore,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IEventAggregator eventAggregator,
        AIRepeatedTurnRepairer repeatedTurnRepairer,
        IAIConversationAccessService accessService,
        AIMemoryTextRedactor memoryTextRedactor,
        AIAttachmentAccessGuard attachmentGuard,
        IAIConversationRunLock runLock,
        ICoreScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider;
        _runLock = runLock;
        _repository = repository;
        _fileStore = fileStore;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _eventAggregator = eventAggregator;
        _repeatedTurnRepairer = repeatedTurnRepairer;
        _accessService = accessService;
        _memoryTextRedactor = memoryTextRedactor;
        _attachmentGuard = attachmentGuard;
    }

    public async Task<AIConversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userKey = GetActingUserKeyOrNull();
        if (userKey is null)
        {
            return null;
        }

        var conversation = await _repository.GetByIdAsync(id, cancellationToken);
        return conversation is not null
               && await _repository.IsOwnerAsync(conversation, userKey.Value, cancellationToken)
            ? (await WithUserStateAsync(conversation, userKey.Value, cancellationToken))
                .WithAccessFor(userKey.Value, AIConversationAccessLevel.Owner)
            : null;
    }

    public async Task<AIConversation?> GetConversationForMemberAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var (conversation, isOwner) = await FindForMemberAsync(id, cancellationToken);
        if (conversation is not null && !isOwner)
        {
            await HideProjectIfNoAccessAsync(conversation, GetRequiredActingUserKey(), cancellationToken);
        }

        return conversation;
    }

    public Task<(IReadOnlyList<AIConversation> Items, int Total)> GetConversationsPagedAsync(
        int skip,
        int take,
        Guid? projectId = null,
        string? search = null,
        bool includeArchived = false,
        CancellationToken cancellationToken = default)
        => GetConversationsPagedAsync(
            new AIConversationListQuery { ProjectId = projectId, Search = search, IncludeArchived = includeArchived },
            skip,
            take,
            cancellationToken);

    public async Task<(IReadOnlyList<AIConversation> Items, int Total)> GetConversationsPagedAsync(
        AIConversationListQuery query,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var userKey = GetActingUserKeyOrNull();
        if (userKey is null)
        {
            return ([], 0);
        }

        return await _repository.GetPagedAsync(userKey.Value, skip, take, query, cancellationToken);
    }

    public async Task<bool> ConversationsExistInProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var userKey = GetActingUserKeyOrNull();
        if (userKey is null)
        {
            return false;
        }

        return await _repository.ExistsByProjectAsync(userKey.Value, projectId, cancellationToken);
    }

    public async Task<AIConversation> CreateConversationAsync(AIConversation conversation, CancellationToken cancellationToken = default)
    {
        // The acting user always owns what they create — never trust a client-supplied UserKey.
        conversation.UserKey = GetRequiredActingUserKey();

        var messages = new EventMessages();
        var savingNotification = new AIConversationSavingNotification(conversation, messages);
        await _eventAggregator.PublishAsync(savingNotification, cancellationToken);
        if (savingNotification.Cancel)
        {
            throw new AIConversationSaveCancelledException(DescribeMessages(messages));
        }

        // Checked after the notification, which may have changed the entity.
        await EnsureProjectUsableAsync(conversation.ProjectId, conversation.UserKey, cancellationToken);
        var requested = AttachmentsOf(conversation);
        var vetted = await _attachmentGuard.VetAsync(AIAttachmentSet.Empty, requested, cancellationToken);
        Apply(conversation, AIAttachmentReconciler.Reconcile(
            null, requested, conversation.UserKey, conversation.UserKey, vetted));

        var created = await _repository.CreateAsync(conversation, cancellationToken);
        created.WithAccessFor(created.UserKey, AIConversationAccessLevel.Owner);

        await PublishSavedAsync(created, AIConversationSaveChange.Created, messages, savingNotification);

        return created;
    }

    public async Task UpdateConversationAsync(AIConversation conversation, CancellationToken cancellationToken = default)
    {
        var existing = await GetOwnedOrThrowAsync(conversation.Id, cancellationToken);

        // Preserve immutable ownership; the caller cannot reassign a conversation to another user. The
        // acting user may be the project's owner standing in, so changes are recorded as theirs, not the starter's.
        var userKey = GetRequiredActingUserKey();
        conversation.UserKey = existing.UserKey;
        conversation.IsArchivedForEveryone = existing.IsArchivedForEveryone;

        // Handlers see the archive as it is, not a default.
        if (conversation.KeepsStoredArchive)
        {
            conversation.IsArchived = existing.IsArchived;
        }

        var messages = new EventMessages();
        var savingNotification = new AIConversationSavingNotification(conversation, messages) { Stored = existing };
        await _eventAggregator.PublishAsync(savingNotification, cancellationToken);
        if (savingNotification.Cancel)
        {
            throw new AIConversationSaveCancelledException(DescribeMessages(messages));
        }

        // A handler that changed it means it.
        if (conversation.IsArchived != existing.IsArchived)
        {
            conversation.KeepsStoredArchive = false;
        }

        if (conversation.ProjectId != existing.ProjectId)
        {
            await EnsureProjectUsableAsync(conversation.ProjectId, userKey, cancellationToken);
        }

        // Outside the write: the check reads content, media and contexts.
        var vettedAttachments = await _attachmentGuard.VetAsync(
            AttachmentsOf(existing), AttachmentsOf(conversation), cancellationToken);

        // The write re-checks the owner's controls, so the acting user is the owner here.
        await _repository.UpdateAsync(
            conversation,
            userKey,
            stored => Apply(conversation, AIAttachmentReconciler.Reconcile(
                AttachmentsOf(stored), AttachmentsOf(conversation), userKey, userKey, vettedAttachments)),
            cancellationToken);

        var change = string.Equals(conversation.Title, existing.Title, StringComparison.Ordinal)
            ? AIConversationSaveChange.None
            : AIConversationSaveChange.Title;
        if (!AIAttachmentReconciler.AreSame(AttachmentsOf(existing), AttachmentsOf(conversation)))
        {
            change |= AIConversationSaveChange.Attachments;
        }

        if (conversation.ProjectId != existing.ProjectId)
        {
            change |= AIConversationSaveChange.Moved;
        }

        if (conversation.IsArchivedForEveryone != existing.IsArchivedForEveryone)
        {
            change |= AIConversationSaveChange.Archived;
        }

        await PublishSavedAsync(conversation, change, messages, savingNotification);
    }

    public async Task<AIConversation> UpdateConversationAttachmentsAsync(
        Guid id,
        IReadOnlyList<Guid> contextIds,
        IReadOnlyList<AIAttachedResource> resources,
        CancellationToken cancellationToken = default)
    {
        var userKey = GetRequiredActingUserKey();
        var conversation = await GetForMemberOrThrowAsync(id, cancellationToken);
        var before = AttachmentsOf(conversation);

        // Handlers see the conversation as it would be saved; only its attachments are written.
        conversation.ContextIds = contextIds.Distinct().ToList();
        conversation.Resources = resources.ToList();

        var messages = new EventMessages();
        var savingNotification = new AIConversationSavingNotification(conversation, messages);
        await _eventAggregator.PublishAsync(savingNotification, cancellationToken);
        if (savingNotification.Cancel)
        {
            throw new AIConversationSaveCancelledException(DescribeMessages(messages));
        }

        var requested = AttachmentsOf(conversation);
        var vetted = await _attachmentGuard.VetAsync(before, requested, cancellationToken);

        var access = AIConversationAccessLevel.Collaborator;
        var updated = await _repository.UpdateAttachmentsAsync(
                id,
                userKey,
                // Guid.Empty is nobody, so a collaborator is held to a collaborator's limits.
                (stored, isOwner) =>
                {
                    access = isOwner ? AIConversationAccessLevel.Owner : AIConversationAccessLevel.Collaborator;
                    Apply(stored, AIAttachmentReconciler.Reconcile(
                        AttachmentsOf(stored), requested, userKey, isOwner ? userKey : Guid.Empty, vetted));
                },
                cancellationToken)
            ?? throw new InvalidOperationException($"Conversation '{id}' was not found for the acting user.");
        // The write is committed: a client that has gone must not stop it being announced.
        updated.WithAccessFor(userKey, access);
        await WithUserStateAsync(updated, userKey, CancellationToken.None);
        if (access != AIConversationAccessLevel.Owner)
        {
            await HideProjectIfNoAccessAsync(updated, userKey, CancellationToken.None);
        }

        await PublishSavedAsync(
            updated,
            AIAttachmentReconciler.AreSame(before, AttachmentsOf(updated))
                ? AIConversationSaveChange.None
                : AIConversationSaveChange.Attachments,
            messages,
            savingNotification);

        return updated;
    }

    public async Task DeleteConversationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var conversation = await GetOwnedOrThrowAsync(id, cancellationToken);

        var messages = new EventMessages();
        var deletingNotification = new AIConversationDeletingNotification(id, messages);
        await _eventAggregator.PublishAsync(deletingNotification, cancellationToken);
        if (deletingNotification.Cancel)
        {
            throw new InvalidOperationException($"Conversation delete cancelled: {DescribeMessages(messages)}");
        }

        // False when the acting user lost the owner's controls since the check above, e.g. the chat was handed
        // over: its files now belong to the new owner.
        if (!await _repository.DeleteAsync(id, GetRequiredActingUserKey(), cancellationToken))
        {
            throw new InvalidOperationException($"Conversation '{id}' was not found for the acting user.");
        }

        // Files are scoped under the conversation id (threadId := conversationId); purge them too. The delete is
        // committed, so neither a client that has gone nor a failed purge stops the announcement.
        try
        {
            await _fileStore.CleanupThreadAsync(id.ToString(), CancellationToken.None);
        }
        finally
        {
            var deletedNotification =
                new AIConversationDeletedNotification(id, messages).WithStateFrom(deletingNotification);
            await _eventAggregator.PublishAfterCommitAsync(_scopeProvider, deletedNotification);
        }
    }

    private static string DescribeMessages(EventMessages messages)
        => string.Join("; ", messages.GetAll().Select(m => m.Message));

    public async Task<(IReadOnlyList<AIMessage> Items, int Total)> GetMessagesPagedAsync(
        Guid conversationId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var (conversation, isOwner) = await FindForMemberAsync(conversationId, cancellationToken);
        if (conversation is null)
        {
            throw NotFound(conversationId);
        }

        var userKey = GetRequiredActingUserKey();
        // The project's owner standing in for the starter reads like any member: their own memory rights apply.
        var isOwnRead = isOwner && conversation.UserKey == userKey;

        // A repeat can span pages, so the repair reads the whole chat (it writes nothing when there is no repeat)
        // and the page is cut from those rows, so a display read is one load. Only the owner's read saves it.
        var history = await _repeatedTurnRepairer.RepairRepeatedTurnsAsync(conversationId, cancellationToken, persist: isOwnRead);

        // Redacted before paging: a remember call and its result can fall on different pages. The owner's read
        // too: after a hand-over the chat holds other people's memory text.
        var rows = await _memoryTextRedactor.RedactAsync(history.Rows, userKey, conversation.UserKey, cancellationToken);
        AIStoredSenders.FillOwner(rows, conversation.UserKey);
        AIToolApprovals.Describe(rows, conversation.UserKey);
        return (rows.Skip(skip).Take(take).ToList(), rows.Count);
    }

    public async Task<string?> GetLastUserMessageTextAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        await GetForMemberOrThrowAsync(conversationId, cancellationToken);
        return await _repository.GetLastUserMessageTextAsync(conversationId, cancellationToken);
    }

    public async Task<Guid?> GetLastAssistantAgentIdAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        await GetForMemberOrThrowAsync(conversationId, cancellationToken);
        return await _repository.GetLastAssistantAgentIdAsync(conversationId, cancellationToken);
    }

    public async Task<int> TruncateAfterLastUserMessageAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var (conversation, isOwner) = await FindForMemberAsync(conversationId, cancellationToken);
        if (conversation is null)
        {
            throw NotFound(conversationId);
        }

        // Held across the check and the delete, so no run can add a message in between.
        var userKey = GetRequiredActingUserKey();
        var run = await _runLock.TryTakeRetryingAsync(conversationId, userKey, CancellationToken.None);
        if (run.LockId is not { } lockId)
        {
            throw run.HolderUserKey is null && await _repository.GetByIdAsync(conversationId, cancellationToken) is null
                ? NotFound(conversationId)
                : new AIConversationRunActiveException(conversationId);
        }

        try
        {
            // The repository checks this again in its transaction; here it keeps handlers out of a refusal.
            if (!isOwner && await _repository.GetLastUserMessageSenderAsync(conversationId, cancellationToken) != userKey)
            {
                throw new AIConversationTruncateForbiddenException(conversationId);
            }

            var messages = new EventMessages();
            var savingNotification = new AIConversationSavingNotification(conversation, messages);
            await _eventAggregator.PublishAsync(savingNotification, cancellationToken);
            if (savingNotification.Cancel)
            {
                throw new AIConversationSaveCancelledException(DescribeMessages(messages));
            }

            var deleted = await _repository.DeleteMessagesAfterLastUserMessageAsync(conversationId, userKey, cancellationToken);

            await PublishSavedAsync(conversation, AIConversationSaveChange.None, messages, savingNotification);

            return deleted;
        }
        finally
        {
            await _runLock.ReleaseAsync(conversationId, lockId);
        }
    }

    public async Task SetConversationPinnedAsync(Guid id, bool isPinned, CancellationToken cancellationToken = default)
    {
        var userKey = await GetReaderOrThrowAsync(id, cancellationToken);
        await _repository.SetUserStateAsync(id, userKey, isPinned: isPinned, cancellationToken: cancellationToken);
    }

    public async Task SetConversationArchivedForMeAsync(Guid id, bool isArchived, CancellationToken cancellationToken = default)
    {
        var userKey = await GetReaderOrThrowAsync(id, cancellationToken);
        await _repository.SetUserStateAsync(id, userKey, isArchived: isArchived, cancellationToken: cancellationToken);
    }

    public async Task SetConversationArchivedForEveryoneAsync(
        Guid id,
        bool isArchived,
        CancellationToken cancellationToken = default)
    {
        var userKey = await GetReaderOrThrowAsync(id, cancellationToken);
        var conversation = await _repository.GetByIdAsync(id, cancellationToken) ?? throw NotFound(id);
        if (!await _repository.IsOwnerAsync(conversation, userKey, cancellationToken))
        {
            throw new AIConversationArchiveForbiddenException(id);
        }

        await WithUserStateAsync(conversation, userKey, cancellationToken);
        conversation.WithAccessFor(userKey, AIConversationAccessLevel.Owner);

        // Nothing others see changes, so nobody is told.
        if (conversation.IsArchivedForEveryone == isArchived)
        {
            await WriteArchiveForEveryoneAsync(id, userKey, isArchived, cancellationToken);
            return;
        }

        conversation.IsArchived = conversation.IsArchivedForEveryone = isArchived;

        var messages = new EventMessages();
        var savingNotification = new AIConversationSavingNotification(conversation, messages);
        await _eventAggregator.PublishAsync(savingNotification, cancellationToken);
        if (savingNotification.Cancel)
        {
            throw new AIConversationSaveCancelledException(DescribeMessages(messages));
        }

        await WriteArchiveForEveryoneAsync(id, userKey, isArchived, cancellationToken);

        await PublishSavedAsync(conversation, AIConversationSaveChange.Archived, messages, savingNotification);
    }

    // The write is committed by now, so this takes no cancellation token.
    private Task PublishSavedAsync(
        AIConversation conversation,
        AIConversationSaveChange change,
        EventMessages messages,
        AIConversationSavingNotification savingNotification)
        => _eventAggregator.PublishAfterCommitAsync(
            _scopeProvider,
            new AIConversationSavedNotification(conversation, messages) { Change = change }
                .WithStateFrom(savingNotification));

    // False when the acting user lost the owner's controls since the check above.
    private async Task WriteArchiveForEveryoneAsync(Guid id, Guid userKey, bool isArchived, CancellationToken cancellationToken)
    {
        if (!await _repository.SetArchivedForEveryoneAsync(id, userKey, isArchived, cancellationToken))
        {
            throw NotFound(id);
        }
    }

    // The acting user, who must be able to read the conversation in some way.
    private async Task<Guid> GetReaderOrThrowAsync(Guid id, CancellationToken cancellationToken)
    {
        if (GetActingUserKeyOrNull() is not { } userKey
            || await _accessService.GetConversationAccessAsync(id, userKey, cancellationToken) == AIConversationAccessLevel.None)
        {
            throw NotFound(id);
        }

        return userKey;
    }

    private async Task<AIConversation> WithUserStateAsync(
        AIConversation conversation,
        Guid userKey,
        CancellationToken cancellationToken)
        => conversation.WithUserState(await _repository.GetUserStateAsync(conversation.Id, userKey, cancellationToken));

    private async Task<AIConversation> GetOwnedOrThrowAsync(Guid id, CancellationToken cancellationToken)
    {
        var conversation = await GetConversationAsync(id, cancellationToken);

        // Not-found and not-owned are deliberately indistinguishable so ownership can't be probed.
        return conversation
            ?? throw new InvalidOperationException($"Conversation '{id}' was not found for the acting user.");
    }

    // Reads only: a write goes through GetOwnedOrThrowAsync.
    private async Task<AIConversation> GetForMemberOrThrowAsync(Guid id, CancellationToken cancellationToken)
        => await GetConversationForMemberAsync(id, cancellationToken) ?? throw NotFound(id);

    // The conversation when the acting user owns or takes part in it, and whether they have the owner's controls.
    private async Task<(AIConversation? Conversation, bool IsOwner)> FindForMemberAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userKey = GetActingUserKeyOrNull();
        if (userKey is null)
        {
            return default;
        }

        var conversation = await _repository.GetByIdAsync(id, cancellationToken);
        if (conversation is null)
        {
            return default;
        }

        await WithUserStateAsync(conversation, userKey.Value, cancellationToken);
        if (await _repository.IsOwnerAsync(conversation, userKey.Value, cancellationToken))
        {
            return (conversation.WithAccessFor(userKey.Value, AIConversationAccessLevel.Owner), true);
        }

        var access = await _accessService.GetConversationAccessAsync(id, userKey.Value, cancellationToken);
        return access >= AIConversationAccessLevel.Collaborator
            ? (conversation.WithAccessFor(userKey.Value, access), false)
            : default;
    }

    // A share on the chat alone gives no access to its project.
    private async Task HideProjectIfNoAccessAsync(AIConversation conversation, Guid userKey, CancellationToken cancellationToken)
        => conversation.HidesProject = conversation.ProjectId is { } projectId
            && await _accessService.GetProjectAccessAsync(projectId, userKey, cancellationToken) == AIConversationAccessLevel.None;

    private static InvalidOperationException NotFound(Guid id)
        => new($"Conversation '{id}' was not found for the acting user.");

    private async Task EnsureProjectUsableAsync(Guid? projectId, Guid userKey, CancellationToken cancellationToken)
    {
        if (projectId is { } id
            && await _accessService.GetProjectAccessAsync(id, userKey, cancellationToken) < AIConversationAccessLevel.Collaborator)
        {
            throw new AIProjectUnavailableException(id);
        }
    }

    private static AIAttachmentSet AttachmentsOf(AIConversation conversation)
        => new(conversation.ContextIds, conversation.ContextAddedBy, conversation.Resources);

    private static void Apply(AIConversation conversation, AIAttachmentSet attachments)
    {
        conversation.ContextIds = attachments.ContextIds;
        conversation.ContextAddedBy = attachments.ContextAddedBy;
        conversation.Resources = attachments.Resources;
    }

    private Guid? GetActingUserKeyOrNull()
        => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key;

    private Guid GetRequiredActingUserKey()
        => GetActingUserKeyOrNull()
            ?? throw new InvalidOperationException("No acting backoffice user is available for this operation.");
}
