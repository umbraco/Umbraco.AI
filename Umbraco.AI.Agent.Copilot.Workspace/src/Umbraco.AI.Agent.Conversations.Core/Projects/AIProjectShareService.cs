using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// Default <see cref="IAIProjectShareService"/>. The project counterpart of
/// <see cref="AIConversationShareService"/>.
/// </summary>
internal sealed class AIProjectShareService : IAIProjectShareService
{
    private readonly IAIProjectShareRepository _shareRepository;
    private readonly IAIProjectRepository _projectRepository;
    private readonly IAIProjectService _projectService;
    private readonly IAIConversationAccessService _accessService;
    private readonly IUserService _userService;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IEventAggregator _eventAggregator;
    private readonly ICoreScopeProvider _scopeProvider;

    public AIProjectShareService(
        IAIProjectShareRepository shareRepository,
        IAIProjectRepository projectRepository,
        IAIProjectService projectService,
        IAIConversationAccessService accessService,
        IUserService userService,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IEventAggregator eventAggregator,
        ICoreScopeProvider scopeProvider)
    {
        _shareRepository = shareRepository;
        _projectRepository = projectRepository;
        _projectService = projectService;
        _accessService = accessService;
        _userService = userService;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _eventAggregator = eventAggregator;
        _scopeProvider = scopeProvider;
    }

    public async Task<IReadOnlyList<AIProjectShare>> ShareProjectAsync(
        Guid projectId,
        IReadOnlyList<Guid> recipientUserKeys,
        AIConversationShareScopeMode scopeMode,
        CancellationToken cancellationToken = default)
    {
        var project = await GetOwnedProjectOrThrowAsync(projectId, cancellationToken);
        var sharedByUserKey = GetRequiredActingUserKey();

        // A project has many conversations, so there is no message a Snapshot could stop at.
        if (scopeMode is not (AIConversationShareScopeMode.Live or AIConversationShareScopeMode.Collaborative))
        {
            throw new AIProjectShareScopeInvalidException(scopeMode);
        }

        if (recipientUserKeys.Contains(sharedByUserKey))
        {
            throw new InvalidOperationException("Cannot share a project with its own owner.");
        }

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
            var share = new AIProjectShare
            {
                ProjectId = projectId,
                SharedWithUserKey = recipientUserKey,
                SharedByUserKey = sharedByUserKey,
                ScopeMode = scopeMode,
            };

            // Null when the project was handed over or deleted since the ownership check above.
            var (saved, wasCreated) = await _shareRepository.SaveAsync(share, cancellationToken)
                ?? throw NotFound(projectId);

            if (wasCreated)
            {
                await _eventAggregator.PublishAfterCommitAsync(
                    _scopeProvider, new AIProjectShareCreatedNotification(saved, project, messages));
            }
            else
            {
                // Their access may be less than before, which whatever serves them live has to hear.
                await _eventAggregator.PublishAfterCommitAsync(
                    _scopeProvider,
                    new AIProjectMembersChangedNotification(projectId, [], messages)
                    {
                        ChangedUserKeys = [recipientUserKey],
                    });
            }
        }

        return await _shareRepository.GetActiveByProjectAsync(projectId, cancellationToken);
    }

    public async Task<IReadOnlyList<AIProjectShare>> GetProjectSharesAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        // Collaborators see who else is on the project; changing that stays the owner's.
        if (await _accessService.GetProjectAccessAsync(projectId, GetRequiredActingUserKey(), cancellationToken)
            < AIConversationAccessLevel.Collaborator)
        {
            throw NotFound(projectId);
        }

        return await _shareRepository.GetActiveByProjectAsync(projectId, cancellationToken);
    }

    public async Task RevokeProjectShareAsync(
        Guid projectId,
        Guid recipientUserKey,
        CancellationToken cancellationToken = default)
    {
        await GetOwnedProjectOrThrowAsync(projectId, cancellationToken);

        if (!await _shareRepository.RevokeAsync(projectId, GetRequiredActingUserKey(), recipientUserKey, cancellationToken))
        {
            throw new InvalidOperationException(
                $"No active share was found for project '{projectId}' and user '{recipientUserKey}'.");
        }

        await PublishMembersChangedAsync(projectId, [recipientUserKey]);
    }

    public async Task LeaveProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var userKey = GetRequiredActingUserKey();

        switch (await _shareRepository.LeaveAsync(projectId, userKey, cancellationToken))
        {
            case AIConversationLeaveResult.Left:
                await PublishMembersChangedAsync(projectId, [userKey]);
                break;
            case AIConversationLeaveResult.IsOwner:
                throw new AIProjectOwnerCannotLeaveException(projectId);
            default:
                throw NotFound(projectId);
        }
    }

    public async Task StopSharingProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var project = await GetOwnedProjectOrThrowAsync(projectId, cancellationToken);

        var removed = await _shareRepository.RevokeAllAsync(projectId, project.UserKey, cancellationToken)
            ?? throw NotFound(projectId);

        if (removed.Count > 0)
        {
            await PublishMembersChangedAsync(projectId, removed);
        }
    }

    public async Task<AIProject> TransferProjectOwnerAsync(
        Guid projectId,
        Guid newOwnerUserKey,
        bool leave,
        CancellationToken cancellationToken = default)
    {
        var oldOwnerKey = (await GetOwnedProjectOrThrowAsync(projectId, cancellationToken)).UserKey;
        if (!await _userService.IsUsableBackOfficeUserAsync(newOwnerUserKey))
        {
            throw new AIProjectNewOwnerInvalidException(projectId, newOwnerUserKey);
        }

        switch (await _shareRepository.TransferOwnerAsync(
                    projectId, oldOwnerKey, newOwnerUserKey, leave, cancellationToken))
        {
            case AIConversationTransferResult.NotOwner:
                throw NotFound(projectId);
            case AIConversationTransferResult.NotCollaborator:
                throw new AIProjectNewOwnerInvalidException(projectId, newOwnerUserKey);
        }

        // Read before anyone is told, so a handler can't change what the caller gets back. The hand-over is
        // committed, so a client that has gone must not stop it being announced.
        var project = await _projectRepository.GetByIdAsync(projectId, CancellationToken.None)
            ?? throw NotFound(projectId);
        project.Access = await _accessService.GetProjectAccessAsync(projectId, oldOwnerKey, CancellationToken.None);

        await PublishMembersChangedAsync(projectId, leave ? [oldOwnerKey] : []);

        return project;
    }

    public async Task<(IReadOnlyList<AISharedProjectSummary> Items, int Total)> GetSharedProjectsPagedAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default)
        => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key is { } userKey
            ? await _shareRepository.GetSharedWithUserPagedAsync(userKey, skip, take, cancellationToken)
            : ([], 0);

    private async Task<AIProject> GetOwnedProjectOrThrowAsync(Guid id, CancellationToken cancellationToken)
        => await _projectService.GetProjectAsync(id, cancellationToken) ?? throw NotFound(id);

    private static InvalidOperationException NotFound(Guid projectId)
        => new($"Project '{projectId}' was not found for the acting user.");

    // Names only those with no access left, who may have been shared with again since. Takes no
    // cancellation token: the change is already committed.
    private async Task PublishMembersChangedAsync(Guid projectId, IReadOnlyList<Guid> revokedUserKeys)
    {
        var removed = new List<Guid>();
        foreach (var userKey in revokedUserKeys)
        {
            if (await _accessService.GetProjectAccessAsync(projectId, userKey, CancellationToken.None)
                == AIConversationAccessLevel.None)
            {
                removed.Add(userKey);
            }
        }

        await _eventAggregator.PublishAfterCommitAsync(
            _scopeProvider,
            new AIProjectMembersChangedNotification(projectId, removed, new EventMessages()));
    }

    private Guid GetRequiredActingUserKey()
        => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key
            ?? throw new InvalidOperationException("No acting backoffice user is available for this operation.");
}
