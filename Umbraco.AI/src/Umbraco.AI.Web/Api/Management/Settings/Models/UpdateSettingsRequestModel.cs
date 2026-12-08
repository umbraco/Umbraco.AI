using System.Text.Json.Serialization;

using Umbraco.AI.Web.Api.Common.Json;

namespace Umbraco.AI.Web.Api.Management.Settings.Models;

/// <summary>
/// Request model for updating AI settings.
/// </summary>
public class UpdateSettingsRequestModel
{
    /// <summary>
    /// The ID of the default profile to use for chat operations.
    /// </summary>
    public Guid? DefaultChatProfileId { get; set; }

    /// <summary>
    /// The ID of the default profile to use for embedding operations.
    /// </summary>
    public Guid? DefaultEmbeddingProfileId { get; set; }

    /// <summary>
    /// The ID of the profile to use for internal classification tasks (e.g., agent routing).
    /// </summary>
    public Guid? ClassifierChatProfileId { get; set; }

    /// <summary>
    /// The ID of the default profile to use for speech-to-text operations.
    /// </summary>
    public Guid? DefaultSpeechToTextProfileId { get; set; }

    /// <summary>
    /// The ID of the default profile to use for image-generation operations.
    /// </summary>
    public Guid? DefaultImageGenerationProfileId { get; set; }

    /// <summary>
    /// The ID of the default profile to use for decision operations.
    /// </summary>
    public Guid? DefaultDecisionProfileId { get; set; }

    /// <summary>
    /// The ID of the default profile to use for extraction operations.
    /// </summary>
    public Guid? DefaultExtractionProfileId { get; set; }

    /// <summary>
    /// How the AI-generated disclosure notice is shown (Always, Dismissible, Off).
    /// Missing or unrecognised values fall back to Always.
    /// </summary>
    public string? DisclosureNoticeMode { get; set; }

    /// <summary>
    /// Whether the signed-in user's personal context is added to AI runs.
    /// <c>true</c> turns it on and <c>false</c> turns it off. A missing value keeps the current saved
    /// value, so an older client can never undo an admin's "off".
    /// </summary>
    public bool? PersonalContextEnabled { get; set; }

    /// <summary>
    /// Values of add-on settings, keyed by their registered setting key. Keys left out are not changed;
    /// an unregistered key or a value of the wrong type is rejected.
    /// </summary>
    [JsonConverter(typeof(ExactKeyMutableDictionaryJsonConverter<object?>))]
    public IDictionary<string, object?>? Additional { get; set; }
}
