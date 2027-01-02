namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// The outcome of <see cref="IAIConversationRunLock.TryTakeAsync"/>.
/// </summary>
/// <param name="LockId">Identifies this run's hold on the lock, or null when it was not taken.</param>
/// <param name="HolderUserKey">
/// The user whose run holds the lock, when it was not taken. Null when the lock was taken, and also when it
/// was not but nobody holds it any more: the conversation is gone, or the other run has just finished.
/// </param>
internal sealed record AIConversationRunLockResult(Guid? LockId, Guid? HolderUserKey)
{
    /// <summary>How long a lock lasts without a heartbeat.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(90);

    /// <summary>How often a running run keeps its lock.</summary>
    public static readonly TimeSpan HeartbeatEvery = TimeSpan.FromSeconds(30);
}
