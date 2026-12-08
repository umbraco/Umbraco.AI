using Umbraco.AI.Core.Settings;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Registers the site-wide memory settings shown on the AI Settings screen.
/// </summary>
internal sealed class AIMemorySettings : IAISettingsProvider
{
    /// <summary>
    /// The key of the site's memory switch (<c>bool</c>, default on).
    /// </summary>
    public const string EnabledKey = "Agent.Memory.Enabled";

    /// <summary>
    /// The key of the site's personal memory policy (<see cref="AIPersonalMemoryPolicy"/>, default <c>Allowed</c>).
    /// </summary>
    public const string PersonalMemoryKey = "Agent.Memory.PersonalMemory";

    /// <inheritdoc />
    public IEnumerable<AISettingDefinition> GetDefinitions()
        =>
    [
        new AISettingDefinition(EnabledKey, typeof(bool), true),
        new AISettingDefinition(PersonalMemoryKey, typeof(AIPersonalMemoryPolicy), AIPersonalMemoryPolicy.Allowed)
    ];
}
