namespace Umbraco.AI.Core.Models;

/// <summary>
/// A capability's declaration of which kinds of input a given model reads natively.
/// </summary>
/// <remarks>
/// <para>
/// Unlike <see cref="AIModelSettingsSupport"/>, which is negative only, this declaration is
/// three-valued: <c>true</c> (the model reads it), <c>false</c> (it does not) and <c>null</c> (the
/// capability says nothing). Silence is not the same as <c>false</c>, so a consumer can tell a model
/// that was described from one that was not. A capability returns this from
/// <see cref="Providers.IAICapability.GetInputSupport"/> and the core capability bases project it into
/// <see cref="AIModelDescriptor.Metadata"/> when the model list is built.
/// </para>
/// </remarks>
public sealed class AIModelInputSupport
{
    /// <summary>
    /// An empty declaration: the capability has nothing to say about this model.
    /// </summary>
    public static readonly AIModelInputSupport Default = new();

    /// <summary>
    /// Whether the model reads PDF files natively, or <c>null</c> when the capability does not say.
    /// </summary>
    public bool? Pdf { get; init; }

    /// <summary>
    /// Whether this declaration says anything at all.
    /// </summary>
    internal bool IsEmpty => Pdf is null;

    /// <summary>
    /// Projects the declaration into the metadata entries carried by <see cref="AIModelDescriptor.Metadata"/>.
    /// Keys for undeclared values are left absent.
    /// </summary>
    /// <remarks>
    /// The capability bases call this for you when they project
    /// <see cref="Providers.IAICapability.GetInputSupport"/> over a model list. It is public for a
    /// capability whose vendor reports support as data and builds its descriptors with the declaration
    /// already attached.
    /// </remarks>
    public IReadOnlyDictionary<string, string> ToMetadata()
    {
        var metadata = new Dictionary<string, string>();

        if (Pdf is { } pdf)
        {
            metadata[AIModelMetadataKeys.InputPdf] = pdf ? "true" : "false";
        }

        return metadata;
    }
}
