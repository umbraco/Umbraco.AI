using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Core.UserData;

/// <summary>
/// Published when an admin erases a user's AI data (not cancelable). Each package that stores
/// data about a user handles this and deletes its own rows.
/// </summary>
public sealed class AIUserDataErasingNotification : StatefulNotification
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIUserDataErasingNotification"/> class.
    /// </summary>
    /// <param name="userKey">The key of the user whose AI data is erased.</param>
    /// <param name="messages">Event messages from the erase operation.</param>
    public AIUserDataErasingNotification(Guid userKey, EventMessages messages)
    {
        UserKey = userKey;
        Messages = messages;
    }

    /// <summary>
    /// Gets the key of the user whose AI data is erased.
    /// </summary>
    public Guid UserKey { get; }

    /// <summary>
    /// Gets the event messages.
    /// </summary>
    public EventMessages Messages { get; }
}
