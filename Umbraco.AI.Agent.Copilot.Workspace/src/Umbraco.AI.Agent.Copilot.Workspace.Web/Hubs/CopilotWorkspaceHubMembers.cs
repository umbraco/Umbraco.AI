namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Whether a user may be sent a chat's live events, asked before every send. An answer is kept briefly, so a
/// streaming reply doesn't query per event.
/// </summary>
/// <remarks>
/// A removed share drops every kept answer at once. A changed role or a disabled user publishes nothing, so
/// those take effect when the answer expires.
/// </remarks>
internal sealed class CopilotWorkspaceHubMembers
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(1);

    private const int MaxEntries = 10_000;
    private const int Attempts = 3;

    private readonly Lock _lock = new();
    private readonly Dictionary<(Guid Conversation, Guid User), (bool IsMember, long Read)> _answers = [];
    private readonly ICopilotWorkspaceHubAccess _access;
    private readonly TimeProvider _timeProvider;
    private long _generation;

    public CopilotWorkspaceHubMembers(ICopilotWorkspaceHubAccess access, TimeProvider timeProvider)
    {
        _access = access;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Whether the user is a member now, or <c>null</c> when that couldn't be decided because access kept
    /// changing while it was read. Throws when it can't be read.
    /// </summary>
    public async Task<bool?> IsMemberAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken)
    {
        var key = (conversationId, userKey);

        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            long generation;
            lock (_lock)
            {
                if (_answers.TryGetValue(key, out var answer) && _timeProvider.GetElapsedTime(answer.Read) < Lifetime)
                {
                    return answer.IsMember;
                }

                generation = _generation;
            }

            var read = _timeProvider.GetTimestamp();
            var isMember = await _access.GetChatMemberAsync(conversationId, userKey, cancellationToken) is not null;

            lock (_lock)
            {
                // Access changed while it was being read, so what was read may be out of date.
                if (generation != _generation)
                {
                    continue;
                }

                if (_answers.Count >= MaxEntries)
                {
                    _answers.Clear();
                }

                _answers[key] = (isMember, read);
                return isMember;
            }
        }

        return null;
    }

    /// <summary>Drops every kept answer.</summary>
    public void Invalidate()
    {
        lock (_lock)
        {
            _generation++;
            _answers.Clear();
        }
    }
}
