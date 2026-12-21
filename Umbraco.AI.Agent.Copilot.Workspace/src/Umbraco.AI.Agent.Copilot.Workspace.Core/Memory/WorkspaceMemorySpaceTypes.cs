namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;

/// <summary>
/// The memory space types the Copilot Workspace owns, beside the Agent package's <c>user</c> and <c>user-agent</c>.
/// </summary>
public static class WorkspaceMemorySpaceTypes
{
    /// <summary>
    /// One project's memory, shared by every chat in it. The space key is the project id.
    /// </summary>
    public const string Project = "project";

    /// <summary>
    /// One shared chat's own memory. The space key is the conversation id.
    /// </summary>
    public const string Conversation = "conversation";
}
