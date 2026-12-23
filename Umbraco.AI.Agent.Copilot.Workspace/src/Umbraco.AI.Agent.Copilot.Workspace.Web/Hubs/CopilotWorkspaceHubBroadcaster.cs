using Microsoft.AspNetCore.SignalR;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>A connection watching a chat, and whose it is.</summary>
internal readonly record struct CopilotWorkspaceHubRecipient(Guid UserKey, string ConnectionId);

/// <summary>
/// Sends a chat's live messages to the other members watching it, without waiting for any of them.
/// </summary>
internal sealed class CopilotWorkspaceHubBroadcaster
{
    // How long a message that must not be lost waits before asking again about access that couldn't be decided.
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(400), TimeSpan.FromSeconds(1)];

    private readonly CopilotWorkspaceHubConnections _connections;
    private readonly CopilotWorkspaceHubMembers _members;
    private readonly IHubContext<CopilotWorkspaceHub> _hub;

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
                    switch (await AskAsync(conversationId, recipient.UserKey, keep, cancellationToken))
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

    // Null when it couldn't be decided. A failed read is thrown once there are no tries left, to be logged.
    private async Task<bool?> AskAsync(Guid conversationId, Guid userKey, bool retry, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var isLastTry = !retry || attempt == RetryDelays.Length;
            try
            {
                var isMember = await _members.IsMemberAsync(conversationId, userKey, cancellationToken);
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
