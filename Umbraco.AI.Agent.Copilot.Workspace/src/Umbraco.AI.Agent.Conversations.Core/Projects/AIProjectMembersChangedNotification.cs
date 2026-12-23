using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// Published after who has access to an <see cref="AIProject"/> has changed: a share was revoked or its access
/// changed, a recipient left, sharing was stopped or the owner changed. Not cancelable, and published after
/// the change is committed (inside an outer scope of the caller's, once that scope completes). A new share
/// publishes <see cref="AIProjectShareCreatedNotification"/> instead.
/// </summary>
public sealed class AIProjectMembersChangedNotification : StatefulNotification
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIProjectMembersChangedNotification"/> class.
    /// </summary>
    /// <param name="projectId">The project whose members changed.</param>
    /// <param name="removedUserKeys">The users who can no longer open the project.</param>
    /// <param name="messages">Event messages from the operation.</param>
    public AIProjectMembersChangedNotification(
        Guid projectId,
        IReadOnlyList<Guid> removedUserKeys,
        EventMessages messages)
    {
        ProjectId = projectId;
        RemovedUserKeys = removedUserKeys;
        Messages = messages;
    }

    /// <summary>Gets the project whose members changed.</summary>
    public Guid ProjectId { get; }

    /// <summary>
    /// Gets the users who have lost all access to the project. Empty when nobody did, for example when the
    /// owner handed over and stayed. Conversations in the project that a listed user started stay theirs.
    /// </summary>
    public IReadOnlyList<Guid> RemovedUserKeys { get; }

    // Whose active share was saved again, possibly with less access. They still have some.
    internal IReadOnlyList<Guid> ChangedUserKeys { get; init; } = [];

    /// <summary>Gets the event messages.</summary>
    public EventMessages Messages { get; }
}
