using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.DependencyInjection;

namespace Umbraco.AI.Agent.Extensions;

/// <summary>
/// Extension methods for <see cref="IUmbracoBuilder"/> for AI memory save check configuration.
/// </summary>
public static partial class UmbracoBuilderExtensions
{
    /// <summary>
    /// Gets the AI memory save check collection builder.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The AI memory save check collection builder.</returns>
    /// <remarks>
    /// Use this to configure the order memory save checks run in. Example:
    /// <code>
    /// builder.AIMemorySaveChecks()
    ///     .Append&lt;MyCheck&gt;()
    ///     .InsertBefore&lt;AIMemoryRulesCheck, MyCheck&gt;();
    /// </code>
    /// </remarks>
    public static AIMemorySaveCheckCollectionBuilder AIMemorySaveChecks(this IUmbracoBuilder builder)
        => builder.WithCollectionBuilder<AIMemorySaveCheckCollectionBuilder>();
}
