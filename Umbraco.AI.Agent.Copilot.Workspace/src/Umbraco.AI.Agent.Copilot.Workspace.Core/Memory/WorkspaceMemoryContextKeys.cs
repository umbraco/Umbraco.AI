namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;

/// <summary>
/// Runtime context keys the Workspace sets for a run so <see cref="WorkspaceMemorySpaceResolver"/> can claim it.
/// </summary>
public static class WorkspaceMemoryContextKeys
{
    /// <summary>
    /// Key (<see cref="Guid"/>) for the id of the project the run's chat belongs to. Absent for a chat outside a project.
    /// </summary>
    public const string ProjectId = "Umbraco.AI.Agent.Copilot.Workspace.ProjectId";
}
