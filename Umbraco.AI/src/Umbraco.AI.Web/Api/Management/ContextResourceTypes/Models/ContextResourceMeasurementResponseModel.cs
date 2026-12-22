namespace Umbraco.AI.Web.Api.Management.ContextResourceTypes.Models;

/// <summary>
/// Response model for how much text a context resource gives the AI.
/// </summary>
public class ContextResourceMeasurementResponseModel
{
    /// <summary>
    /// The number of characters in the text the AI would get. Null when the resource could not be measured.
    /// </summary>
    public int? Characters { get; set; }

    /// <summary>
    /// The number of words in the text the AI would get. Null when the resource could not be measured.
    /// </summary>
    public int? Words { get; set; }

    /// <summary>
    /// The outcome of the measurement.
    /// </summary>
    public required ContextResourceMeasurementStatusModel Status { get; set; }

    /// <summary>
    /// A short English sentence describing where the text came from, for display. Not localized.
    /// </summary>
    public string? Detail { get; set; }

    /// <summary>
    /// The most characters of an Always-injected resource the AI is given before it is cut.
    /// </summary>
    public required int AlwaysLimitCharacters { get; set; }
}
