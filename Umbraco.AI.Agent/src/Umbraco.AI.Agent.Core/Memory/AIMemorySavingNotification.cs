using Umbraco.AI.Core.Models.Notifications;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Published before a memory is saved, edited, moved, kept, restored or forgotten (cancelable).
/// </summary>
public sealed class AIMemorySavingNotification : AIEntitySavingNotification<AIMemory>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIMemorySavingNotification"/> class.
    /// </summary>
    /// <param name="memory">The memory as it will be saved.</param>
    /// <param name="messages">Event messages from the operation.</param>
    public AIMemorySavingNotification(AIMemory memory, EventMessages messages)
        : base(memory, messages)
    { }
}
