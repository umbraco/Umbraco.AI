using Umbraco.AI.Agent.Core.Templates;
using Umbraco.Cms.Core.DependencyInjection;

namespace Umbraco.AI.Agent.Extensions;

/// <summary>
/// Extension methods for <see cref="IUmbracoBuilder"/> for agent template collection configuration.
/// </summary>
public static partial class UmbracoBuilderExtensions
{
    /// <summary>
    /// Gets the agent template collection builder.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The agent template collection builder.</returns>
    /// <remarks>
    /// Use this to add or exclude templates from the collection. Example:
    /// <code>
    /// builder.AIAgentTemplates()
    ///     .Add&lt;MyTemplate&gt;()
    ///     .Exclude&lt;SomeUnwantedTemplate&gt;();
    /// </code>
    /// </remarks>
    public static AIAgentTemplateCollectionBuilder AIAgentTemplates(this IUmbracoBuilder builder)
        => builder.WithCollectionBuilder<AIAgentTemplateCollectionBuilder>();
}
