using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// The memory space resolvers, in the order they run.
/// </summary>
public sealed class AIMemorySpaceResolverCollection : BuilderCollectionBase<IAIMemorySpaceResolver>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIMemorySpaceResolverCollection"/> class.
    /// </summary>
    /// <param name="items">A factory function that returns the resolver instances.</param>
    public AIMemorySpaceResolverCollection(Func<IEnumerable<IAIMemorySpaceResolver>> items)
        : base(items)
    { }

    /// <summary>
    /// Asks each resolver in order to claim the run.
    /// </summary>
    /// <param name="context">The run.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The first space claimed, or <c>null</c> when none claims it.</returns>
    public async Task<AIMemorySpace?> ResolveSpaceAsync(
        AIMemorySpaceRunContext context,
        CancellationToken cancellationToken = default)
    {
        foreach (var resolver in this)
        {
            var space = await resolver.ResolveSpaceAsync(context, cancellationToken).ConfigureAwait(false);
            if (space is not null)
            {
                return space;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the resolver that owns a space type.
    /// </summary>
    /// <param name="spaceType">The space type.</param>
    /// <returns>The first resolver that owns it, or <c>null</c> when none does.</returns>
    public IAIMemorySpaceResolver? FindOwner(string spaceType)
        => this.FirstOrDefault(r => r.SpaceTypes.Contains(spaceType, StringComparer.Ordinal));
}
