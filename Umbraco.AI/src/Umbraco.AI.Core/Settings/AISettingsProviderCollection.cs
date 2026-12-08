using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Core.Settings;

/// <summary>
/// A collection of add-on settings providers.
/// </summary>
public sealed class AISettingsProviderCollection : BuilderCollectionBase<IAISettingsProvider>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AISettingsProviderCollection"/> class.
    /// </summary>
    /// <param name="items">A factory function that returns the provider instances.</param>
    public AISettingsProviderCollection(Func<IEnumerable<IAISettingsProvider>> items)
        : base(items)
    { }

    /// <summary>
    /// Gets every registered setting definition. When two providers register the same key, the first wins.
    /// </summary>
    public IReadOnlyDictionary<string, AISettingDefinition> GetDefinitions()
    {
        var definitions = new Dictionary<string, AISettingDefinition>(StringComparer.Ordinal);
        foreach (var definition in this.SelectMany(p => p.GetDefinitions()))
        {
            definitions.TryAdd(definition.Key, definition);
        }

        return definitions;
    }
}
