using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;

namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// Default <see cref="IAIProjectService"/>. Enforces per-user ownership on top of the repository.
/// </summary>
internal sealed class AIProjectService : IAIProjectService
{
    private readonly IAIProjectRepository _repository;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IEventAggregator _eventAggregator;
    private readonly IAIConversationAccessService _accessService;
    private readonly AIAttachmentAccessGuard _attachmentGuard;
    private readonly ICoreScopeProvider _scopeProvider;

    public AIProjectService(
        IAIProjectRepository repository,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IEventAggregator eventAggregator,
        IAIConversationAccessService accessService,
        AIAttachmentAccessGuard attachmentGuard,
        ICoreScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider;
        _repository = repository;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _eventAggregator = eventAggregator;
        _accessService = accessService;
        _attachmentGuard = attachmentGuard;
    }

    public async Task<AIProject?> GetProjectAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userKey = GetActingUserKeyOrNull();
        if (userKey is null)
        {
            return null;
        }

        var project = await _repository.GetByIdAsync(id, cancellationToken);
        return project is not null && project.UserKey == userKey.Value
            ? WithAccess(project, AIConversationAccessLevel.Owner)
            : null;
    }

    public async Task<AIProject?> GetProjectForReaderAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userKey = GetActingUserKeyOrNull();
        if (userKey is null || await _repository.GetByIdAsync(id, cancellationToken) is not { } project)
        {
            return null;
        }

        var access = project.UserKey == userKey.Value
            ? AIConversationAccessLevel.Owner
            : await _accessService.GetProjectAccessAsync(id, userKey.Value, cancellationToken);
        return access == AIConversationAccessLevel.None ? null : WithAccess(project, access);
    }

    public async Task<(IReadOnlyList<AIProject> Items, int Total)> GetProjectsPagedAsync(
        int skip,
        int take,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var userKey = GetActingUserKeyOrNull();
        if (userKey is null)
        {
            return ([], 0);
        }

        var (items, total) = await _repository.GetPagedAsync(userKey.Value, skip, take, search, cancellationToken);
        foreach (var project in items)
        {
            WithAccess(project, AIConversationAccessLevel.Owner);
        }

        return (items, total);
    }

    public async Task<AIProject> SaveProjectAsync(AIProject project, CancellationToken cancellationToken = default)
    {
        var userKey = GetRequiredActingUserKey();

        var isUpdate = false;
        AIProject? existing = null;
        if (project.Id != Guid.Empty)
        {
            existing = await _repository.GetByIdAsync(project.Id, cancellationToken);
            isUpdate = existing is not null;
            if (existing is not null && existing.UserKey != userKey)
            {
                throw new InvalidOperationException($"Project '{project.Id}' was not found for the acting user.");
            }
        }

        // Never trust a client-supplied UserKey — the acting user owns what they save.
        project.UserKey = userKey;

        // Publish the (cancelable) saving notification before persisting.
        var messages = new EventMessages();
        var savingNotification = new AIProjectSavingNotification(project, messages);
        await _eventAggregator.PublishAsync(savingNotification, cancellationToken);
        if (savingNotification.Cancel)
        {
            var errorMessages = string.Join("; ", messages.GetAll().Select(m => m.Message));
            throw new InvalidOperationException($"Project save cancelled: {errorMessages}");
        }

        // Outside the write: the check reads content, media and contexts.
        var vetted = await _attachmentGuard.VetAsync(
            existing is null ? AIAttachmentSet.Empty : AttachmentsOf(existing), AttachmentsOf(project), cancellationToken);

        var saved = await _repository.SaveAsync(
            project,
            stored =>
            {
                // A project deleted since the check above mustn't be written back: it may have been handed
                // over first, and this would give it to the old owner again.
                if (stored is null ? isUpdate : stored.UserKey != userKey)
                {
                    throw new InvalidOperationException($"Project '{project.Id}' was not found for the acting user.");
                }

                Apply(project, AIAttachmentReconciler.Reconcile(
                    stored is null ? null : AttachmentsOf(stored), AttachmentsOf(project), userKey, userKey, vetted));
            },
            cancellationToken);
        WithAccess(saved, AIConversationAccessLevel.Owner);

        // A new project has no members to tell.
        var change = existing is null ? AIProjectSaveChange.None : AttachmentChange(AttachmentsOf(existing), saved);
        if (existing is not null && !string.Equals(existing.Name, saved.Name, StringComparison.Ordinal))
        {
            change |= AIProjectSaveChange.Name;
        }

        var savedNotification =
            new AIProjectSavedNotification(saved, messages) { Change = change }.WithStateFrom(savingNotification);
        await _eventAggregator.PublishAfterCommitAsync(_scopeProvider, savedNotification);

        return saved;
    }

    public async Task<AIProject> UpdateProjectAttachmentsAsync(
        Guid id,
        IReadOnlyList<Guid> contextIds,
        IReadOnlyList<AIAttachedResource> resources,
        CancellationToken cancellationToken = default)
    {
        var userKey = GetRequiredActingUserKey();
        var project = await _accessService.GetProjectAccessAsync(id, userKey, cancellationToken) >= AIConversationAccessLevel.Collaborator
            ? await _repository.GetByIdAsync(id, cancellationToken)
            : null;
        if (project is null)
        {
            throw new InvalidOperationException($"Project '{id}' was not found for the acting user.");
        }

        var before = AttachmentsOf(project);

        // Handlers see the project as it would be saved; only its attachments are written.
        project.ContextIds = contextIds.Distinct().ToList();
        project.Resources = resources.ToList();

        var messages = new EventMessages();
        var savingNotification = new AIProjectSavingNotification(project, messages);
        await _eventAggregator.PublishAsync(savingNotification, cancellationToken);
        if (savingNotification.Cancel)
        {
            throw new AIProjectSaveCancelledException(string.Join("; ", messages.GetAll().Select(m => m.Message)));
        }

        var requested = AttachmentsOf(project);
        var vetted = await _attachmentGuard.VetAsync(before, requested, cancellationToken);

        var updated = await _repository.UpdateAttachmentsAsync(
                id,
                userKey,
                stored => Apply(stored, AIAttachmentReconciler.Reconcile(
                    AttachmentsOf(stored), requested, userKey, stored.UserKey, vetted)),
                cancellationToken)
            ?? throw new InvalidOperationException($"Project '{id}' was not found for the acting user.");
        WithAccess(
            updated,
            updated.UserKey == userKey ? AIConversationAccessLevel.Owner : AIConversationAccessLevel.Collaborator);

        var savedNotification =
            new AIProjectSavedNotification(updated, messages) { Change = AttachmentChange(before, updated) }
                .WithStateFrom(savingNotification);
        await _eventAggregator.PublishAfterCommitAsync(_scopeProvider, savedNotification);

        return updated;
    }

    public async Task DeleteProjectAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var project = await GetProjectAsync(id, cancellationToken);
        if (project is null)
        {
            // Not-found and not-owned are deliberately indistinguishable so ownership can't be probed.
            throw new InvalidOperationException($"Project '{id}' was not found for the acting user.");
        }

        // Publish the (cancelable) deleting notification. A project that still owns conversations is
        // blocked here (mirrors the connection/profile "in use" guard) so conversations are never left
        // with a dangling project reference.
        var messages = new EventMessages();
        var deletingNotification = new AIProjectDeletingNotification(id, messages);
        await _eventAggregator.PublishAsync(deletingNotification, cancellationToken);

        if (deletingNotification.Cancel)
        {
            var errorMessages = string.Join("; ", messages.GetAll().Select(m => m.Message));
            throw new InvalidOperationException($"Project delete cancelled: {errorMessages}");
        }

        // Ownership and the conversations in it can have changed since the checks above, and the handler
        // only counts the acting user's conversations.
        switch (await _repository.DeleteAsync(id, project.UserKey, cancellationToken))
        {
            case AIProjectDeleteResult.NotOwner:
                throw new InvalidOperationException($"Project '{id}' was not found for the acting user.");
            case AIProjectDeleteResult.InUse:
                throw new AIProjectInUseException(id);
        }

        var deletedNotification = new AIProjectDeletedNotification(id, messages).WithStateFrom(deletingNotification);
        await _eventAggregator.PublishAfterCommitAsync(_scopeProvider, deletedNotification);
    }

    private static AIProject WithAccess(AIProject project, AIConversationAccessLevel access)
    {
        project.Access = access;
        return project;
    }

    private static AIProjectSaveChange AttachmentChange(AIAttachmentSet before, AIProject saved)
        => AIAttachmentReconciler.AreSame(before, AttachmentsOf(saved))
            ? AIProjectSaveChange.None
            : AIProjectSaveChange.Attachments;

    private static AIAttachmentSet AttachmentsOf(AIProject project)
        => new(project.ContextIds, project.ContextAddedBy, project.Resources);

    private static void Apply(AIProject project, AIAttachmentSet attachments)
    {
        project.ContextIds = attachments.ContextIds;
        project.ContextAddedBy = attachments.ContextAddedBy;
        project.Resources = attachments.Resources;
    }

    private Guid? GetActingUserKeyOrNull()
        => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key;

    private Guid GetRequiredActingUserKey()
        => GetActingUserKeyOrNull()
            ?? throw new InvalidOperationException("No acting backoffice user is available for this operation.");
}
