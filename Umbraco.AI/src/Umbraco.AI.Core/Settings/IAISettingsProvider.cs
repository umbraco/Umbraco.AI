namespace Umbraco.AI.Core.Settings;

/// <summary>
/// Lets an add-on register settings that are stored and served with the AI settings.
/// </summary>
public interface IAISettingsProvider
{
    /// <summary>
    /// Gets the settings this provider registers.
    /// </summary>
    IEnumerable<AISettingDefinition> GetDefinitions();
}
