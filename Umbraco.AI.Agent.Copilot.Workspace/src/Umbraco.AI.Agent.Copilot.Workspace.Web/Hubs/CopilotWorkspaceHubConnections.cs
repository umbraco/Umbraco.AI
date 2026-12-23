using Microsoft.Extensions.Logging;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// The open hub connections: whose each one is, and the one chat it watches.
/// </summary>
/// <remarks>
/// Held in this server's memory, with no SignalR backplane: a load-balanced backoffice only reaches the
/// tabs connected to the same server.
/// </remarks>
internal sealed class CopilotWorkspaceHubConnections
{
    internal const int MaxConnectionsPerUser = 30;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Connection> _connections = new(StringComparer.Ordinal);
    private readonly ILogger<CopilotWorkspaceHubConnections> _logger;

    public CopilotWorkspaceHubConnections(ILogger<CopilotWorkspaceHubConnections> logger) => _logger = logger;

    /// <summary>
    /// Adds a connection, unless its user already has <see cref="MaxConnectionsPerUser"/>.
    /// </summary>
    public bool TryAdd(string connectionId, Guid userKey, Action abort)
    {
        lock (_lock)
        {
            if (_connections.Values.Count(c => c.UserKey == userKey) >= MaxConnectionsPerUser)
            {
                return false;
            }

            return _connections.TryAdd(connectionId, new Connection(userKey, abort, new CopilotWorkspaceHubOutbox(_logger)));
        }
    }

    public void Remove(string connectionId)
    {
        Connection? removed;
        lock (_lock)
        {
            _connections.Remove(connectionId, out removed);
        }

        removed?.Outbox.Close();
    }

    /// <summary>Whether the connection is here.</summary>
    public bool IsOpen(string connectionId)
    {
        lock (_lock)
        {
            return _connections.ContainsKey(connectionId);
        }
    }

    /// <summary>
    /// Queues a send to a connection without waiting for it; see <see cref="CopilotWorkspaceHubOutbox.TryPost"/>.
    /// Does nothing for a connection that isn't here, or while a send with the same <paramref name="latestKey"/>
    /// is still waiting to start.
    /// </summary>
    public void Post(
        string connectionId,
        Func<CancellationToken, Task> send,
        int bytes,
        bool keep = false,
        object? latestKey = null)
    {
        Connection? connection;
        lock (_lock)
        {
            if (!_connections.TryGetValue(connectionId, out connection)
                || (latestKey is not null && !connection.Waiting.Add(latestKey)))
            {
                return;
            }
        }

        if (latestKey is null)
        {
            connection.Outbox.TryPost(send, bytes, keep);
            return;
        }

        var posted = connection.Outbox.TryPost(
            cancellationToken =>
            {
                StopWaiting(connection, latestKey);
                return send(cancellationToken);
            },
            bytes,
            keep);

        if (!posted)
        {
            StopWaiting(connection, latestKey);
        }
    }

    private void StopWaiting(Connection connection, object latestKey)
    {
        lock (_lock)
        {
            connection.Waiting.Remove(latestKey);
        }
    }

    /// <summary>Completes when everything queued so far for the open connections has been sent or dropped.</summary>
    internal Task WhenIdleAsync()
    {
        lock (_lock)
        {
            return Task.WhenAll(_connections.Values.Select(c => c.Outbox.Idle).ToList());
        }
    }

    /// <summary>
    /// Sets the chat a connection watches. Does nothing for a connection that isn't here.
    /// </summary>
    public void Watch(string connectionId, Guid conversationId)
    {
        lock (_lock)
        {
            if (_connections.TryGetValue(connectionId, out var connection))
            {
                connection.Watching = conversationId;
            }
        }
    }

    /// <summary>
    /// Stops a connection watching a chat, if that's the one it watches.
    /// </summary>
    public void Unwatch(string connectionId, Guid conversationId)
    {
        lock (_lock)
        {
            if (_connections.TryGetValue(connectionId, out var connection) && connection.Watching == conversationId)
            {
                connection.Watching = null;
            }
        }
    }

    /// <summary>
    /// A snapshot of the connections watching a chat, by user. Watching doesn't prove access, so check
    /// each user before sending to them.
    /// </summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<string>> GetWatchers(Guid conversationId)
    {
        lock (_lock)
        {
            return _connections
                .Where(c => c.Value.Watching == conversationId)
                .GroupBy(c => c.Value.UserKey, c => c.Key)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.ToList());
        }
    }

    /// <summary>The users with an open connection.</summary>
    public IReadOnlyList<Guid> GetUsers()
    {
        lock (_lock)
        {
            return _connections.Values.Select(c => c.UserKey).Distinct().ToList();
        }
    }

    /// <summary>A snapshot of all of a user's connections, whatever they watch.</summary>
    public IReadOnlyList<string> GetUserConnections(Guid userKey)
    {
        lock (_lock)
        {
            return _connections.Where(c => c.Value.UserKey == userKey).Select(c => c.Key).ToList();
        }
    }

    /// <summary>
    /// Removes and closes all of a user's connections.
    /// </summary>
    public void AbortUser(Guid userKey)
    {
        List<Connection> removed = [];

        lock (_lock)
        {
            foreach (var (connectionId, connection) in _connections.Where(c => c.Value.UserKey == userKey).ToList())
            {
                _connections.Remove(connectionId);
                removed.Add(connection);
            }
        }

        // Outside the lock: aborting can run the disconnect, which removes from this map.
        foreach (var connection in removed)
        {
            connection.Outbox.Close();

            try
            {
                connection.Abort();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Couldn't close a Copilot Workspace hub connection");
            }
        }
    }

    private sealed class Connection(Guid userKey, Action abort, CopilotWorkspaceHubOutbox outbox)
    {
        public Guid UserKey { get; } = userKey;

        public Action Abort { get; } = abort;

        public CopilotWorkspaceHubOutbox Outbox { get; } = outbox;

        public Guid? Watching { get; set; }

        // The keys of the latest-only sends not yet started.
        public HashSet<object> Waiting { get; } = [];
    }
}
