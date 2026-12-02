namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// The built-in resolver, always last: a run with a user and an agent uses "you + this agent".
/// It owns the <c>user</c> and <c>user-agent</c> space types and lets only the user whose key is
/// the space key read or change them.
/// </summary>
public sealed class UserAgentMemorySpaceResolver : IAIMemorySpaceResolver
{
    private static readonly string[] _spaceTypes = [AIMemorySpaceTypes.User, AIMemorySpaceTypes.UserAgent];

    /// <inheritdoc />
    public IReadOnlyCollection<string> SpaceTypes => _spaceTypes;

    /// <inheritdoc />
    public Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default)
        => Task.FromResult<AIMemorySpace?>(context.UserKey is { } userKey
            ? new AIMemorySpace(AIMemorySpaceTypes.UserAgent, userKey, context.AgentId)
            : null);

    /// <inheritdoc />
    public Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
        => Task.FromResult(Owns(space) && space.SpaceKey == userKey);

    /// <inheritdoc />
    public Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
        => Task.FromResult(Owns(space) && space.SpaceKey == userKey);

    private static bool Owns(AIMemorySpace space)
        => space.SpaceType == AIMemorySpaceTypes.User || space.SpaceType == AIMemorySpaceTypes.UserAgent;
}
