namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// The outcome of a memory service operation.
/// </summary>
public enum AIMemoryOperationStatus
{
    /// <summary>
    /// The operation worked.
    /// </summary>
    Success,

    /// <summary>
    /// The memory or space doesn't exist, isn't in a state the operation applies to, or the user may not
    /// see or change it. The API answers all of these with a 404 so access never leaks.
    /// </summary>
    NotFound,

    /// <summary>
    /// A handler cancelled the saving or deleting notification.
    /// </summary>
    Cancelled,

    /// <summary>
    /// The text is empty.
    /// </summary>
    EmptyText,

    /// <summary>
    /// The text is over 300 characters.
    /// </summary>
    TextTooLong,

    /// <summary>
    /// The layer already holds its maximum of active memories.
    /// </summary>
    Full,

    /// <summary>
    /// A lesson can't live in "about you".
    /// </summary>
    LessonInAboutYou,

    /// <summary>
    /// "About you" isn't allowed for this agent, user or site.
    /// </summary>
    AboutYouNotAllowed,

    /// <summary>
    /// A held memory can't be moved; it has to be kept first.
    /// </summary>
    MemoryHeld,

    /// <summary>
    /// A <c>replaces</c> list is too long, or names a memory that isn't an active memory in the same layer.
    /// </summary>
    InvalidReplaces,

    /// <summary>
    /// The space is malformed: "about you" with an agent, or "you + this agent" without one.
    /// </summary>
    InvalidSpace,

    /// <summary>
    /// The user's personal memory switch couldn't be stored.
    /// </summary>
    PreferenceNotSaved,

    /// <summary>
    /// An edited text looks like a secret, such as a password or key, and memories can't hold those.
    /// </summary>
    SecretRefused,

    /// <summary>
    /// A save check refused an edited text for a reason other than a secret.
    /// </summary>
    SaveRefused,

    /// <summary>
    /// Memory is switched off for the agent a memory was to move to.
    /// </summary>
    AgentMemoryOff
}
