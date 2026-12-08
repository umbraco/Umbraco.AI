using System.Text.Json;

namespace Umbraco.AI.Core.Settings;

/// <summary>
/// Describes one add-on setting: its key, value type and default.
/// </summary>
/// <remarks>
/// Keys are namespaced by package, e.g. <c>Agent.Memory.Enabled</c>.
/// </remarks>
public sealed class AISettingDefinition
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AISettingDefinition"/> class.
    /// </summary>
    /// <param name="key">The setting key, unique across packages.</param>
    /// <param name="type">The type of the setting's value.</param>
    /// <param name="defaultValue">The value used when nothing is saved. Must be assignable to <paramref name="type"/>.</param>
    public AISettingDefinition(string key, Type type, object? defaultValue = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(type);

        if (defaultValue is not null && !type.IsInstanceOfType(defaultValue))
        {
            throw new ArgumentException($"The default for '{key}' is not a {type.Name}.", nameof(defaultValue));
        }

        Key = key;
        Type = type;
        DefaultValue = defaultValue;
    }

    /// <summary>
    /// Gets the setting key.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets the type of the setting's value.
    /// </summary>
    public Type Type { get; }

    /// <summary>
    /// Gets the value used when nothing is saved.
    /// </summary>
    public object? DefaultValue { get; }

    /// <summary>
    /// Converts a raw value (already typed, or a JSON element from a request) to this definition's type.
    /// </summary>
    /// <param name="raw">The raw value.</param>
    /// <param name="value">The converted value when the conversion succeeds.</param>
    /// <returns><c>true</c> when <paramref name="raw"/> is a valid value for this setting.</returns>
    public bool TryConvert(object? raw, out object? value)
    {
        value = null;

        switch (raw)
        {
            case null:
                return Nullable.GetUnderlyingType(Type) is not null || !Type.IsValueType;
            case JsonElement element:
                try
                {
                    value = JsonSerializer.Deserialize(element, Type, Constants.DefaultJsonSerializerOptions);
                    return value is not null || Nullable.GetUnderlyingType(Type) is not null || !Type.IsValueType;
                }
                catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
                {
                    return false;
                }
            default:
                if (Type.IsInstanceOfType(raw))
                {
                    value = raw;
                    return true;
                }

                return false;
        }
    }
}
