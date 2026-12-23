namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Lets one reply run at a time in a conversation, across servers. The lock is stored on the conversation
/// row and goes stale, so it can be taken again, after <see cref="AIConversationRunLockResult.StaleAfter"/>
/// without a heartbeat. It does not check who may run the conversation; the caller does.
/// </summary>
internal interface IAIConversationRunLock
{
    /// <summary>
    /// Takes the lock for a new run, if it is free or stale.
    /// </summary>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="userKey">The user sending the message.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<AIConversationRunLockResult> TryTakeAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Keeps a running run's lock from going stale. Returns false, changing nothing, when the run no longer
    /// holds it: another run took it over, or the conversation was deleted.
    /// </summary>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="lockId">The <see cref="AIConversationRunLockResult.LockId"/> of the run.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<bool> HeartbeatAsync(Guid conversationId, Guid lockId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Frees the lock if this run still holds it; otherwise does nothing. It takes no cancellation token on
    /// purpose, so a run whose request was cancelled still frees the lock.
    /// </summary>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="lockId">The <see cref="AIConversationRunLockResult.LockId"/> of the run.</param>
    Task ReleaseAsync(Guid conversationId, Guid lockId);
}

internal static class AIConversationRunLockExtensions
{
    /// <summary>
    /// Takes the lock, trying once more when nobody holds it: the other run finished in between.
    /// </summary>
    public static async Task<AIConversationRunLockResult> TryTakeRetryingAsync(
        this IAIConversationRunLock runLock,
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var result = await runLock.TryTakeAsync(conversationId, userKey, cancellationToken);
        return result is { LockId: null, HolderUserKey: null }
            ? await runLock.TryTakeAsync(conversationId, userKey, cancellationToken)
            : result;
    }
}
