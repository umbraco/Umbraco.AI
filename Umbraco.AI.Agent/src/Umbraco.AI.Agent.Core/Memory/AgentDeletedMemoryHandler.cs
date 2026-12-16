using Umbraco.AI.Agent.Core.Agents;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Deletes the "you + this agent" memories of an agent when the agent is deleted.
/// </summary>
internal sealed class AgentDeletedMemoryHandler : INotificationAsyncHandler<AIAgentDeletedNotification>
{
    private readonly IAIMemoryService _service;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentDeletedMemoryHandler"/> class.
    /// </summary>
    public AgentDeletedMemoryHandler(IAIMemoryService service)
        => _service = service;

    /// <inheritdoc />
    public async Task HandleAsync(AIAgentDeletedNotification notification, CancellationToken cancellationToken)
        => await _service.DeleteMemoriesByAgentAsync(notification.EntityId, cancellationToken);
}
