using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.DependencyInjection;

namespace Umbraco.AI.Agent.Extensions;

/// <summary>
/// Extension methods for <see cref="IUmbracoBuilder"/> for AI memory space resolver configuration.
/// </summary>
public static partial class UmbracoBuilderExtensions
{
    /// <summary>
    /// Gets the AI memory space resolver collection builder.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The AI memory space resolver collection builder.</returns>
    /// <remarks>
    /// Use this to add a memory space. Insert before the built-in fallback so it stays last. Example:
    /// <code>
    /// builder.AIMemorySpaceResolvers()
    ///     .InsertBefore&lt;UserAgentMemorySpaceResolver, MyResolver&gt;();
    /// </code>
    /// </remarks>
    public static AIMemorySpaceResolverCollectionBuilder AIMemorySpaceResolvers(this IUmbracoBuilder builder)
        => builder.WithCollectionBuilder<AIMemorySpaceResolverCollectionBuilder>();
}
