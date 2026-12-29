using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// What a host's run endpoint needs before it runs a reply in a conversation: whether the signed-in user may
/// send to it, and the conversation's run lock, so one reply runs at a time.
/// </summary>
internal sealed class AIConversationRunCoordinator
{
    private readonly IAIConversationRepository _repository;
    private readonly IAIConversationRunLock _runLock;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IUserService _userService;
    private readonly ILogger<AIConversationRunCoordinator> _logger;

    internal AIConversationRunCoordinator(
        IAIConversationRepository repository,
        IAIConversationRunLock runLock,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUserService userService,
        ILogger<AIConversationRunCoordinator> logger)
    {
        _repository = repository;
        _runLock = runLock;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _userService = userService;
        _logger = logger;
    }

    internal TimeSpan HeartbeatInterval { get; init; } = AIConversationRunLockResult.HeartbeatEvery;

    private Guid? ActingUserKey => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key;

    /// <summary>
    /// Gets a conversation the signed-in user may send messages to: its owner or a collaborator. Null for
    /// everyone else. It costs at most one query more than reading the conversation.
    /// </summary>
    internal async Task<AIConversation?> FindConversationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (ActingUserKey is not { } userKey
            || await _repository.GetByIdAsync(id, cancellationToken) is not { } conversation)
        {
            return null;
        }

        if (conversation.ProjectId is null && conversation.UserKey == userKey)
        {
            return conversation.WithAccessFor(userKey, AIConversationAccessLevel.Owner);
        }

        if (await _repository.GetAccessFactsAsync(id, userKey, cancellationToken) is not { } facts)
        {
            return null;
        }

        if (facts.IsOwner(conversation.ProjectId, conversation.UserKey, userKey))
        {
            return conversation.WithAccessFor(userKey, AIConversationAccessLevel.Owner);
        }

        return facts.IsCollaborator
            ? conversation.WithAccessFor(userKey, AIConversationAccessLevel.Collaborator)
            : null;
    }

    /// <summary>
    /// Takes the conversation's run lock for the signed-in user. The caller has checked their access with
    /// <see cref="FindConversationAsync"/>, and must release the run it gets back. Access is checked again
    /// under the lock, so someone removed in between doesn't get one last run: run with the conversation
    /// returned here, not the earlier one.
    /// </summary>
    internal async Task<AIConversationRunStart> TryStartAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userKey = ActingUserKey
            ?? throw new InvalidOperationException("No acting backoffice user is available for this operation.");

        // Not cancellable: a take cut off after it committed would leave a lock nobody releases.
        var result = await _runLock.TryTakeRetryingAsync(id, userKey, CancellationToken.None);
        if (result.LockId is { } lockId)
        {
            var run = new AIConversationRun(id, lockId, _repository, _runLock, HeartbeatInterval, _logger) { UserKey = userKey };
            AIConversation? conversation = null;
            try
            {
                conversation = await FindConversationAsync(id, cancellationToken);
            }
            finally
            {
                if (conversation is null)
                {
                    await run.ReleaseAsync();
                }
            }

            return conversation is null
                ? new AIConversationRunStart(null, ConversationGone: true, SenderUserKey: userKey)
                : new AIConversationRunStart(run, Conversation: conversation);
        }

        if (result.HolderUserKey is not { } holder)
        {
            return new AIConversationRunStart(
                null,
                ConversationGone: await _repository.GetByIdAsync(id, cancellationToken) is null,
                SenderUserKey: userKey);
        }

        var names = await AIUserNames.ResolveAsync(_userService, [holder]);
        return new AIConversationRunStart(
            null, HolderUserKey: holder, HolderUserName: names.GetValueOrDefault(holder), SenderUserKey: userKey);
    }
}
