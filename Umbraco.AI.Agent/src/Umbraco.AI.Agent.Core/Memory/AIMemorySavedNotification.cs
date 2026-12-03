using Umbraco.AI.Core.Models.Notifications;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Published after a memory is saved, edited, moved, kept, restored or forgotten (not cancelable).
/// </summary>
public sealed class AIMemorySavedNotification : AIEntitySavedNotification<AIMemory>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIMemorySavedNotification"/> class.
    /// </summary>
    /// <param name="memory">The memory that was saved.</param>
    /// <param name="messages">Event messages from the operation.</param>
    public AIMemorySavedNotification(AIMemory memory, EventMessages messages)
        : base(memory, messages)
    { }
}
