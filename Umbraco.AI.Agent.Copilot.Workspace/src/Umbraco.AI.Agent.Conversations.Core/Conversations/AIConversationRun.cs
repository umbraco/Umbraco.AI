using Microsoft.Extensions.Logging;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// The outcome of <see cref="AIConversationRunCoordinator.TryStartAsync"/>: the run, or why there is none.
/// </summary>
/// <param name="Run">The run holding the lock, or null.</param>
/// <param name="ConversationGone">There is no run because the conversation is gone, or no longer theirs to send to.</param>
/// <param name="HolderUserKey">The user whose reply is running, when known.</param>
/// <param name="HolderUserName">Their name, when known.</param>
/// <param name="SenderUserKey">The user whose run was refused.</param>
/// <param name="Conversation">With a run, the conversation as read under its lock.</param>
internal sealed record AIConversationRunStart(
    AIConversationRun? Run,
    bool ConversationGone = false,
    Guid? HolderUserKey = null,
    string? HolderUserName = null,
    Guid SenderUserKey = default,
    AIConversation? Conversation = null);

/// <summary>
/// One run's hold on a conversation's run lock. Release it when the run is over, however it ends.
/// </summary>
internal sealed class AIConversationRun
{
    private readonly Guid _conversationId;
    private readonly Guid _lockId;
    private readonly IAIConversationRepository _repository;
    private readonly IAIConversationRunLock _runLock;
    private readonly TimeSpan _heartbeatInterval;
    private readonly ILogger _logger;
    private readonly Lock _releaseGate = new();
    private Task? _release;
    private Action? _released;

    internal AIConversationRun(
        Guid conversationId,
        Guid lockId,
        IAIConversationRepository repository,
        IAIConversationRunLock runLock,
        TimeSpan heartbeatInterval,
        ILogger logger)
    {
        _conversationId = conversationId;
        _lockId = lockId;
        _repository = repository;
        _runLock = runLock;
        _heartbeatInterval = heartbeatInterval;
        _logger = logger;
    }

    /// <summary>Who the run belongs to.</summary>
    internal Guid UserKey { get; init; }

    /// <summary>What the run has produced, for saving it if it is cut short.</summary>
    internal AIRunRecorder Recorder { get; } = new();

    /// <summary>The longest a cut short run is kept locked while it is saved; well within the stale window.</summary>
    internal TimeSpan SaveTimeout { get; init; } = TimeSpan.FromSeconds(15);

    // The two reads agent selection needs. The run's access was checked when it started.
    public Task<string?> GetLastUserMessageTextAsync(CancellationToken cancellationToken = default)
        => _repository.GetLastUserMessageTextAsync(_conversationId, cancellationToken);

    public Task<Guid?> GetLastAssistantAgentIdAsync(CancellationToken cancellationToken = default)
        => _repository.GetLastAssistantAgentIdAsync(_conversationId, cancellationToken);

    /// <summary>
    /// Keeps the lock from going stale until the returned heartbeat is disposed, which waits for a heartbeat
    /// in flight.
    /// </summary>
    public AIConversationRunHeartbeat KeepAlive()
        => new(_conversationId, _lockId, _runLock, _heartbeatInterval, _logger);

    /// <summary>Whether the run still holds the lock. Also refreshes it.</summary>
    public Task<bool> HoldsLockAsync(CancellationToken cancellationToken = default)
        => _runLock.HeartbeatAsync(_conversationId, _lockId, cancellationToken);

    /// <summary>
    /// Calls <paramref name="released"/> once the run has let its lock go, however it ended. Also when the lock
    /// could not be released, and so goes stale by itself. Register it before the run is released.
    /// </summary>
    public void OnReleased(Action released) => _released += released;

    /// <summary>
    /// Saves what a cut short run produced, then frees the lock. Safe to call more than once: every call
    /// completes when the lock is free. A failure is logged: the lock then goes stale by itself.
    /// </summary>
    public Task ReleaseAsync()
    {
        lock (_releaseGate)
        {
            return _release ??= SaveAndReleaseAsync();
        }
    }

    private async Task SaveAndReleaseAsync()
    {
        await SaveCutShortRunAsync();

        try
        {
            await _runLock.ReleaseAsync(_conversationId, _lockId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Conversation {ConversationId}: the run lock could not be released.", _conversationId);
        }

        try
        {
            _released?.Invoke();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Conversation {ConversationId}: the end of a run could not be passed on.", _conversationId);
        }
    }

    private async Task SaveCutShortRunAsync()
    {
        if (!Recorder.NeedsSave || Recorder.Save is not { } save)
        {
            return;
        }

        try
        {
            // Never the request's token, which is often what cut the run short.
            using var timeout = new CancellationTokenSource(SaveTimeout);
            Task saving;

            // Its own flow, so an abandoned save never shares a database scope with what comes after.
            using (ExecutionContext.SuppressFlow())
            {
                saving = Task.Run(async () =>
                {
                    // Also restarts the stale window, so no other run can start while this one is saved. A run
                    // that lost its lock writes nothing over the newer one.
                    if (await _runLock.HeartbeatAsync(_conversationId, _lockId, timeout.Token))
                    {
                        await save(timeout.Token);
                    }
                });
            }

            await saving.WaitAsync(timeout.Token);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Conversation {ConversationId}: what a cut short run produced could not be saved.", _conversationId);
        }
    }
}

/// <summary>
/// Refreshes a run lock in the background.
/// </summary>
internal sealed class AIConversationRunHeartbeat : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly CancellationTokenSource _lost = new();
    private readonly Task _loop;

    internal AIConversationRunHeartbeat(
        Guid conversationId,
        Guid lockId,
        IAIConversationRunLock runLock,
        TimeSpan interval,
        ILogger logger)
    {
        // Without the flow, the loop would share the caller's ambient database scope.
        using (ExecutionContext.SuppressFlow())
        {
            _loop = Task.Run(() => BeatAsync(conversationId, lockId, runLock, interval, logger));
        }
    }

    /// <summary>Cancelled when the run no longer holds the lock: it was taken over, or the chat was deleted.</summary>
    public CancellationToken Lost => _lost.Token;

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _loop;
        _stop.Dispose();
    }

    private async Task BeatAsync(
        Guid conversationId,
        Guid lockId,
        IAIConversationRunLock runLock,
        TimeSpan interval,
        ILogger logger)
    {
        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(_stop.Token))
            {
                try
                {
                    if (!await runLock.HeartbeatAsync(conversationId, lockId, _stop.Token))
                    {
                        logger.LogWarning(
                            "Conversation {ConversationId}: the run lost its lock and is being stopped.", conversationId);
                        await _lost.CancelAsync();
                        return;
                    }
                }
                catch (Exception ex) when (!_stop.IsCancellationRequested)
                {
                    // One failed call costs nothing: the lock goes stale only after several.
                    logger.LogWarning(ex, "Conversation {ConversationId}: a run lock heartbeat failed.", conversationId);
                }
            }
        }
        catch (Exception) when (_stop.IsCancellationRequested)
        {
            // Stopped.
        }
    }
}
