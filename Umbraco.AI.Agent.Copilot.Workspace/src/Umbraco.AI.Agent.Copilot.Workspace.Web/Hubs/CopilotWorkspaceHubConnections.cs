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

            return _connections.TryAdd(connectionId, new Connection(userKey, abort));
        }
    }

    public void Remove(string connectionId)
    {
        lock (_lock)
        {
            _connections.Remove(connectionId);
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

    /// <summary>
    /// Removes and closes all of a user's connections.
    /// </summary>
    public void AbortUser(Guid userKey)
    {
        List<Action> aborts = [];

        lock (_lock)
        {
            foreach (var (connectionId, connection) in _connections.Where(c => c.Value.UserKey == userKey).ToList())
            {
                _connections.Remove(connectionId);
                aborts.Add(connection.Abort);
            }
        }

        // Outside the lock: aborting can run the disconnect, which removes from this map.
        foreach (var abort in aborts)
        {
            try
            {
                abort();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Couldn't close a Copilot Workspace hub connection");
            }
        }
    }

    private sealed class Connection(Guid userKey, Action abort)
    {
        public Guid UserKey { get; } = userKey;

        public Action Abort { get; } = abort;

        public Guid? Watching { get; set; }
    }
}
