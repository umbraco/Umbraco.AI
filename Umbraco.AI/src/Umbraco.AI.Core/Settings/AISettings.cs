using Umbraco.AI.Core.Models;

namespace Umbraco.AI.Core.Settings;

/// <summary>
/// Represents AI settings configurable via the backoffice.
/// </summary>
public sealed class AISettings : IAIAuditableEntity
{
    /// <summary>
    /// The fixed ID for the AI settings entity.
    /// </summary>
    public static Guid SettingsId = new("672BF83C-97E0-4D04-9D33-23FC2E5EBE42");

    /// <inheritdoc />
    public Guid Id => SettingsId;

    /// <summary>
    /// The ID of the default profile to use for chat operations.
    /// </summary>
    [AISetting]
    public Guid? DefaultChatProfileId { get; set; }

    /// <summary>
    /// The ID of the default profile to use for embedding operations.
    /// </summary>
    [AISetting]
    public Guid? DefaultEmbeddingProfileId { get; set; }

    /// <summary>
    /// The ID of the default profile to use for speech-to-text operations.
    /// </summary>
    [AISetting]
    public Guid? DefaultSpeechToTextProfileId { get; set; }

    /// <summary>
    /// The ID of the default profile to use for image-generation operations.
    /// </summary>
    [AISetting]
    public Guid? DefaultImageGenerationProfileId { get; set; }

    /// <summary>
    /// The ID of the default profile to use for decision operations.
    /// </summary>
    [AISetting]
    public Guid? DefaultDecisionProfileId { get; set; }

    /// <summary>
    /// The ID of the default profile to use for extraction operations.
    /// </summary>
    [AISetting]
    public Guid? DefaultExtractionProfileId { get; set; }

    /// <summary>
    /// The ID of the profile to use for internal classification tasks (e.g., agent routing).
    /// Falls back to the default chat profile if not set.
    /// </summary>
    [AISetting]
    public Guid? ClassifierChatProfileId { get; set; }

    /// <summary>
    /// How the backoffice shows the notice that tells users a response is AI-generated.
    /// Defaults to <see cref="AIDisclosureNoticeMode.Always"/>.
    /// </summary>
    [AISetting]
    public AIDisclosureNoticeMode DisclosureNoticeMode { get; set; } = AIDisclosureNoticeMode.Always;

    /// <summary>
    /// Whether the signed-in user's personal context is added to AI runs. Switching it off leaves
    /// the stored personal data untouched. Defaults to <c>true</c>.
    /// </summary>
    [AISetting]
    public bool PersonalContextEnabled { get; set; } = true;

    /// <summary>
    /// Values of add-on settings, keyed by the key their <see cref="AISettingDefinition"/> registers.
    /// </summary>
    /// <remarks>
    /// Reads return registered keys only. Saves touch the keys present here and leave other stored settings alone.
    /// </remarks>
    public IDictionary<string, object?> AdditionalValues { get; set; } = new Dictionary<string, object?>();

    /// <inheritdoc />
    public DateTime DateCreated { get; internal set; }

    /// <inheritdoc />
    public DateTime DateModified { get; internal set; }

    /// <inheritdoc />
    public Guid? CreatedByUserId { get; internal set; }

    /// <inheritdoc />
    public Guid? ModifiedByUserId { get; internal set; }
}
