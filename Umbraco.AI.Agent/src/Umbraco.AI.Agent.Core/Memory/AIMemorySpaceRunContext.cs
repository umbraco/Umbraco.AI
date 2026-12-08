using Umbraco.AI.Core.RuntimeContext;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// What a memory space resolver sees when a run starts.
/// </summary>
public sealed class AIMemorySpaceRunContext
{
    /// <summary>
    /// The agent running.
    /// </summary>
    public required Guid AgentId { get; init; }

    /// <summary>
    /// The signed-in user, or <c>null</c> when the run has no user.
    /// </summary>
    public Guid? UserKey { get; init; }

    /// <summary>
    /// The run's runtime context, which carries the properties a resolver claims on.
    /// </summary>
    public required AIRuntimeContext RuntimeContext { get; init; }
}
