using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// Published after a <em>new</em> <see cref="AIProjectShare"/> row is created for a recipient (not
/// cancelable: it has already happened). Never published when an existing recipient's active share only
/// changes its scope mode.
/// </summary>
public sealed class AIProjectShareCreatedNotification : StatefulNotification
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIProjectShareCreatedNotification"/> class.
    /// </summary>
    /// <param name="share">The share row that was created.</param>
    /// <param name="project">The project the share belongs to.</param>
    /// <param name="messages">Event messages from the share operation.</param>
    public AIProjectShareCreatedNotification(AIProjectShare share, AIProject project, EventMessages messages)
    {
        Share = share;
        Project = project;
        Messages = messages;
    }

    /// <summary>Gets the share row that was created.</summary>
    public AIProjectShare Share { get; }

    /// <summary>Gets the project the share belongs to.</summary>
    public AIProject Project { get; }

    /// <summary>Gets the event messages.</summary>
    public EventMessages Messages { get; }
}
