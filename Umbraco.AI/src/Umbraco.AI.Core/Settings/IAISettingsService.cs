namespace Umbraco.AI.Core.Settings;

/// <summary>
/// Service for managing AI settings.
/// </summary>
public interface IAISettingsService
{
    /// <summary>
    /// Gets the current AI settings.
    /// </summary>
    Task<AISettings> GetSettingsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the AI settings.
    /// </summary>
    Task<AISettings> SaveSettingsAsync(AISettings settings, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the value of a registered add-on setting, or its default when nothing is saved.
    /// </summary>
    /// <typeparam name="T">The type of the setting's value.</typeparam>
    /// <param name="key">The registered setting key.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <remarks>
    /// A default interface member so an existing implementation still compiles; the built-in service overrides it.
    /// </remarks>
    Task<T?> GetSettingValueAsync<T>(string key, CancellationToken cancellationToken = default)
        => throw new NotSupportedException($"{GetType().Name} does not support add-on settings.");
}
