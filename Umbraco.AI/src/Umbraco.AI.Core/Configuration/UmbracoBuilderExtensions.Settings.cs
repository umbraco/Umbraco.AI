using Umbraco.AI.Core.Settings;
using Umbraco.Cms.Core.DependencyInjection;

namespace Umbraco.AI.Extensions;

/// <summary>
/// Extension methods for <see cref="IUmbracoBuilder"/> for AI settings configuration.
/// </summary>
public static partial class UmbracoBuilderExtensions
{
    /// <summary>
    /// Gets the AI settings provider collection builder.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The AI settings provider collection builder.</returns>
    /// <remarks>
    /// Use this to register add-on settings. Example:
    /// <code>
    /// builder.AISettingsProviders().Add&lt;MySettingsProvider&gt;();
    /// </code>
    /// </remarks>
    public static AISettingsProviderCollectionBuilder AISettingsProviders(this IUmbracoBuilder builder)
        => builder.WithCollectionBuilder<AISettingsProviderCollectionBuilder>();
}
