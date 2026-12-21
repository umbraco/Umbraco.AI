using Umbraco.AI.Core.Models.Notifications;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Published after a memory is deleted (not cancelable).
/// </summary>
public sealed class AIMemoryDeletedNotification : AIEntityDeletedNotification<AIMemory>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIMemoryDeletedNotification"/> class.
    /// </summary>
    /// <param name="memoryId">The id of the memory that was deleted.</param>
    /// <param name="messages">Event messages from the operation.</param>
    public AIMemoryDeletedNotification(Guid memoryId, EventMessages messages)
        : base(memoryId, messages)
    { }
}
