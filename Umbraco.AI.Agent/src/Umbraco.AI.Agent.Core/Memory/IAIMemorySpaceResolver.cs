namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Decides which memory space a run uses and who may read or change the spaces it owns.
/// Register with <c>builder.AIMemorySpaceResolvers()</c>.
/// </summary>
/// <remarks>
/// Resolvers run in order and the first one that claims the run wins. The built-in
/// <see cref="UserAgentMemorySpaceResolver"/> is registered last as the fallback, so insert your own
/// with <c>InsertBefore&lt;UserAgentMemorySpaceResolver, MyResolver&gt;()</c>.
/// </remarks>
public interface IAIMemorySpaceResolver
{
    /// <summary>
    /// The space types this resolver owns. It answers access for them, and no other resolver may.
    /// </summary>
    IReadOnlyCollection<string> SpaceTypes { get; }

    /// <summary>
    /// Claims a run by returning the space it uses.
    /// </summary>
    /// <param name="context">The run.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The space, or <c>null</c> to pass so the next resolver decides.</returns>
    Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether a user may read the memories in a space of a type this resolver owns.
    /// </summary>
    /// <param name="space">The space.</param>
    /// <param name="userKey">The signed-in user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether a user may change or delete the memories in a space of a type this resolver owns.
    /// </summary>
    /// <param name="space">The space.</param>
    /// <param name="userKey">The signed-in user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default);
}
