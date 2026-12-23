using Microsoft.AspNetCore.SignalR;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>A connection watching a chat, and whose it is.</summary>
internal readonly record struct CopilotWorkspaceHubRecipient(Guid UserKey, string ConnectionId);

/// <summary>
/// Sends live messages to members' connections, without waiting for any of them.
/// </summary>
internal sealed class CopilotWorkspaceHubBroadcaster
{
    private const int ChangeBytes = 256;

    // How long a message that must not be lost waits before asking again about access that couldn't be decided.
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(400), TimeSpan.FromSeconds(1)];

    private readonly CopilotWorkspaceHubConnections _connections;
    private readonly CopilotWorkspaceHubMembers _members;
    private readonly IHubContext<CopilotWorkspaceHub> _hub;
    private readonly Lock _lock = new();
    private Task _inOrder = Task.CompletedTask;

    public CopilotWorkspaceHubBroadcaster(
        CopilotWorkspaceHubConnections connections,
        CopilotWorkspaceHubMembers members,
        IHubContext<CopilotWorkspaceHub> hub)
    {
        _connections = connections;
        _members = members;
        _hub = hub;
    }

    /// <summary>
    /// The connections watching a chat, leaving out <paramref name="exceptUserKey"/>'s. Watching doesn't prove
    /// access; <see cref="Send"/> checks it.
    /// </summary>
    public IReadOnlyList<CopilotWorkspaceHubRecipient> GetRecipients(Guid conversationId, Guid exceptUserKey)
        => _connections.GetWatchers(conversationId)
            .Where(w => w.Key != exceptUserKey)
            .SelectMany(w => w.Value.Select(connectionId => new CopilotWorkspaceHubRecipient(w.Key, connectionId)))
            .ToList();

    /// <summary>
    /// Queues a message for each recipient. When its turn comes, a recipient who is no longer a member gets
    /// nothing and stops watching. Nothing is sent while that can't be decided.
    /// </summary>
    /// <param name="recipients">From <see cref="GetRecipients"/>.</param>
    /// <param name="conversationId">The chat the message belongs to.</param>
    /// <param name="method">The client method.</param>
    /// <param name="message">Builds the message for one recipient, by their user key.</param>
    /// <param name="bytes">Roughly how much the message holds.</param>
    /// <param name="keep">
    /// Whether it must not be lost, to a full queue or to access that can't be decided for a moment.
    /// </param>
    /// <param name="onlyLatest">
    /// Whether one still waiting for the same recipient makes this one unneeded. Only for a message built
    /// when it is sent, so the waiting one is up to date.
    /// </param>
    public void Send(
        IReadOnlyList<CopilotWorkspaceHubRecipient> recipients,
        Guid conversationId,
        string method,
        Func<Guid, CancellationToken, Task<object>> message,
        int bytes,
        bool keep = false,
        bool onlyLatest = false)
    {
        foreach (var recipient in recipients)
        {
            _connections.Post(
                recipient.ConnectionId,
                async cancellationToken =>
                {
                    switch (await AskAsync(
                        token => _members.IsMemberAsync(conversationId, recipient.UserKey, token),
                        keep,
                        cancellationToken))
                    {
                        case null:
                            return;
                        case false:
                            _connections.Unwatch(recipient.ConnectionId, conversationId);
                            return;
                    }

                    await _hub.Clients.Client(recipient.ConnectionId).SendAsync(
                        method, await message(recipient.UserKey, cancellationToken), cancellationToken);
                },
                bytes,
                keep,
                onlyLatest ? (conversationId, method) : null);
        }
    }

    /// <summary>
    /// Queues a message about a change to every connection of some users, whatever they watch. It must not be
    /// lost, so it is kept in a full queue.
    /// </summary>
    /// <param name="userKeys">Who it may be for.</param>
    /// <param name="method">The client method.</param>
    /// <param name="mayReceive">
    /// Asked for each connection when its turn to send comes. <c>null</c> when it can't be decided yet.
    /// </param>
    /// <param name="message">Builds the message for one recipient, or <c>null</c> to send them nothing.</param>
    /// <param name="latestKey">
    /// Makes this one unneeded while one with the same key still waits for the connection. Only for a message
    /// that says to read something again.
    /// </param>
    public void SendToUsers(
        IEnumerable<Guid> userKeys,
        string method,
        Func<Guid, CancellationToken, Task<bool?>> mayReceive,
        Func<Guid, CancellationToken, Task<object?>> message,
        object? latestKey = null)
    {
        foreach (var userKey in userKeys)
        {
            foreach (var connectionId in _connections.GetUserConnections(userKey))
            {
                _connections.Post(
                    connectionId,
                    async cancellationToken =>
                    {
                        if (await AskAsync(token => mayReceive(userKey, token), true, cancellationToken) == true
                            && await message(userKey, cancellationToken) is { } built)
                        {
                            await _hub.Clients.Client(connectionId).SendAsync(method, built, cancellationToken);
                        }
                    },
                    ChangeBytes,
                    keep: true,
                    latestKey);
            }
        }
    }

    /// <summary>
    /// Runs work after the caller has moved on, one at a time in the order given, outside the caller's request
    /// and database scope. For working out who to send to.
    /// </summary>
    public void RunInOrder(Func<Task> work)
    {
        lock (_lock)
        {
            var previous = _inOrder;
            using (ExecutionContext.IsFlowSuppressed() ? default(AsyncFlowControl?) : ExecutionContext.SuppressFlow())
            {
                _inOrder = Task.Run(async () =>
                {
                    // One that failed must not stop the ones behind it.
                    await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    await work();
                });
            }
        }
    }

    /// <summary>Completes when the work given so far has run.</summary>
    internal Task WhenIdleAsync()
    {
        lock (_lock)
        {
            return _inOrder.ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }

    // Null when it couldn't be decided. A failed read is thrown once there are no tries left, to be logged.
    private static async Task<bool?> AskAsync(
        Func<CancellationToken, Task<bool?>> ask,
        bool retry,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var isLastTry = !retry || attempt == RetryDelays.Length;
            try
            {
                var isMember = await ask(cancellationToken);
                if (isMember is not null || isLastTry)
                {
                    return isMember;
                }
            }
            catch (Exception) when (!isLastTry && !cancellationToken.IsCancellationRequested)
            {
                // Asked again below.
            }

            await Task.Delay(RetryDelays[attempt], cancellationToken);
        }
    }
}
