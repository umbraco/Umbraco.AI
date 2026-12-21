namespace Umbraco.AI.Core.Settings;

/// <summary>
/// Thrown when settings are saved with an unregistered key or a value of the wrong type.
/// </summary>
public sealed class AISettingsValidationException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AISettingsValidationException"/> class.
    /// </summary>
    /// <param name="message">What is wrong with the settings.</param>
    public AISettingsValidationException(string message)
        : base(message)
    { }
}
