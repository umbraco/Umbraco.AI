using System.ComponentModel.DataAnnotations;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Models;

/// <summary>
/// Request model for moving a memory to another layer.
/// </summary>
public class MoveMemoryRequestModel
{
    /// <summary>
    /// The target space type.
    /// </summary>
    [Required]
    public string SpaceType { get; set; } = string.Empty;

    /// <summary>
    /// The target space key.
    /// </summary>
    [Required]
    public Guid SpaceKey { get; set; }

    /// <summary>
    /// The agent the move is for: the target agent for <c>user-agent</c>, and the agent whose mode
    /// decides whether "about you" is allowed. Defaults to the memory's own agent.
    /// </summary>
    public Guid? AgentId { get; set; }
}
