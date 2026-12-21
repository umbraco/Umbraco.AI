using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Core.Settings;

/// <summary>
/// A lazy collection builder for add-on settings providers.
/// </summary>
/// <remarks>
/// Order doesn't matter, so this is not an ordered collection.
/// </remarks>
public class AISettingsProviderCollectionBuilder
    : LazyCollectionBuilderBase<AISettingsProviderCollectionBuilder, AISettingsProviderCollection, IAISettingsProvider>
{
    /// <inheritdoc />
    protected override AISettingsProviderCollectionBuilder This => this;
}
