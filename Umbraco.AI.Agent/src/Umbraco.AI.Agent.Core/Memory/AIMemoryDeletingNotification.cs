using Umbraco.AI.Core.Models.Notifications;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Published before a memory is deleted (cancelable).
/// </summary>
public sealed class AIMemoryDeletingNotification : AIEntityDeletingNotification<AIMemory>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIMemoryDeletingNotification"/> class.
    /// </summary>
    /// <param name="memoryId">The id of the memory being deleted.</param>
    /// <param name="messages">Event messages from the operation.</param>
    public AIMemoryDeletingNotification(Guid memoryId, EventMessages messages)
        : base(memoryId, messages)
    { }
}
