using System.ComponentModel.DataAnnotations;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Models;

/// <summary>
/// The memories the signed-in user has with one agent.
/// </summary>
public class MineAgentMemoryResponseModel
{
    /// <summary>
    /// The agent.
    /// </summary>
    [Required]
    public Guid AgentId { get; set; }

    /// <summary>
    /// The agent's name.
    /// </summary>
    [Required]
    public string AgentName { get; set; } = string.Empty;

    /// <summary>
    /// Whether the agent's memory mode is Off.
    /// </summary>
    [Required]
    public bool MemoryOff { get; set; }

    /// <summary>
    /// The user's "you + this agent" memories.
    /// </summary>
    [Required]
    public IReadOnlyList<MemoryResponseModel> Memories { get; set; } = [];
}
