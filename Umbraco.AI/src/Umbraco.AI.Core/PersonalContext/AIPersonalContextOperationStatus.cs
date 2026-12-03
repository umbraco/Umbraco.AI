namespace Umbraco.AI.Core.PersonalContext;

/// <summary>
/// The outcome of saving a personal context.
/// </summary>
public enum AIPersonalContextOperationStatus
{
    /// <summary>
    /// The set was saved.
    /// </summary>
    Success,

    /// <summary>
    /// No backoffice user is signed in.
    /// </summary>
    NotSignedIn,

    /// <summary>
    /// A picked context doesn't exist or the user can't list it.
    /// </summary>
    ContextNotAvailable,

    /// <summary>
    /// A resource's type isn't a registered resource type.
    /// </summary>
    UnknownResourceType,

    /// <summary>
    /// A resource ID appears twice in the save, or already belongs to another user.
    /// </summary>
    DuplicateResourceId,

    /// <summary>
    /// A resource ID is already used by a resource in a site AI Context. Resolution lets the later
    /// resource win on a shared ID, so a personal resource must never reuse one.
    /// </summary>
    ResourceIdUsedByContext,
}
