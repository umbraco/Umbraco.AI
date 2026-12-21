using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;

/// <summary>
/// Deletes a project's memories when the project is deleted.
/// </summary>
internal sealed class ProjectDeletedMemoryHandler : INotificationAsyncHandler<AIProjectDeletedNotification>
{
    private readonly IAIMemoryService _service;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProjectDeletedMemoryHandler"/> class.
    /// </summary>
    public ProjectDeletedMemoryHandler(IAIMemoryService service)
        => _service = service;

    /// <inheritdoc />
    public async Task HandleAsync(AIProjectDeletedNotification notification, CancellationToken cancellationToken)
        => await _service.DeleteMemoriesBySpaceAsync(
            new AIMemorySpace(WorkspaceMemorySpaceTypes.Project, notification.EntityId),
            cancellationToken);
}
