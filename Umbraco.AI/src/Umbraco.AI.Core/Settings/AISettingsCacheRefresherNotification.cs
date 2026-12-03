using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Sync;

namespace Umbraco.AI.Core.Settings;

/// <summary>
/// Notification published when the AI settings cache is refreshed on a server.
/// </summary>
internal sealed class AISettingsCacheRefresherNotification : CacheRefresherNotification
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AISettingsCacheRefresherNotification"/> class.
    /// </summary>
    /// <param name="messageObject">The refresh payload.</param>
    /// <param name="messageType">The type of refresh.</param>
    public AISettingsCacheRefresherNotification(object messageObject, MessageType messageType)
        : base(messageObject, messageType)
    {
    }
}
