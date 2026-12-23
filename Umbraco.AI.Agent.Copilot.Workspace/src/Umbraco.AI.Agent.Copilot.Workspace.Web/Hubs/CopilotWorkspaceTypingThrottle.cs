namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Lets each user's typing signal through once a second, across all their tabs and chats.
/// </summary>
internal sealed class CopilotWorkspaceTypingThrottle
{
    internal static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, long> _lastEntered = [];
    private readonly TimeProvider _timeProvider;

    public CopilotWorkspaceTypingThrottle(TimeProvider timeProvider) => _timeProvider = timeProvider;

    public bool TryEnter(Guid userKey)
    {
        lock (_lock)
        {
            if (_lastEntered.TryGetValue(userKey, out var last) && _timeProvider.GetElapsedTime(last) < Interval)
            {
                return false;
            }

            _lastEntered[userKey] = _timeProvider.GetTimestamp();
            return true;
        }
    }
}
