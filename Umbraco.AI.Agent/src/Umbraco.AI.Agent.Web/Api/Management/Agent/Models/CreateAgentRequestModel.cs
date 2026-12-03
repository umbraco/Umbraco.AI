using System.ComponentModel.DataAnnotations;

namespace Umbraco.AI.Agent.Web.Api.Management.Agent.Models;

/// <summary>
/// Request model for creating a agent.
/// </summary>
public class CreateAgentRequestModel
{
    /// <summary>
    /// The unique alias (URL-safe identifier).
    /// </summary>
    [Required]
    [StringLength(100, MinimumLength = 1)]
    [RegularExpression(@"^[a-zA-Z0-9_-]+$", ErrorMessage = "Alias must contain only letters, numbers, hyphens, and underscores.")]
    public required string Alias { get; init; }

    /// <summary>
    /// The display name.
    /// </summary>
    [Required]
    [StringLength(255, MinimumLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Optional description.
    /// </summary>
    [StringLength(1000)]
    public string? Description { get; init; }

    /// <summary>
    /// The type of agent to create ("standard" or "orchestrated").
    /// </summary>
    [Required]
    public required string AgentType { get; init; }

    /// <summary>
    /// The linked profile ID.
    /// When null, the default chat profile from Settings will be used.
    /// </summary>
    public Guid? ProfileId { get; init; }

    /// <summary>
    /// Optional guardrail IDs for safety and compliance checks.
    /// </summary>
    public IEnumerable<Guid>? GuardrailIds { get; init; }

    /// <summary>
    /// Optional surface IDs that categorize this agent for specific purposes.
    /// </summary>
    public IEnumerable<string>? SurfaceIds { get; init; }

    /// <summary>
    /// Keys of the user groups allowed to use this agent. Empty or missing means everyone.
    /// </summary>
    public IEnumerable<Guid>? AllowedUserGroupIds { get; init; }

    /// <summary>
    /// Optional scope defining where this agent is available.
    /// If null, agent is available in all contexts (backwards compatible).
    /// </summary>
    public AIAgentScopeModel? Scope { get; init; }

    /// <summary>
    /// Optional starter prompts shown as clickable chips in an empty chat for this agent.
    /// </summary>
    public IEnumerable<AIStarterPromptModel>? StarterPrompts { get; init; }

    /// <summary>
    /// Type-specific configuration for this agent.
    /// </summary>
    public AgentConfigModel? Config { get; init; }

    /// <summary>
    /// Optional ID of an installed agent template to link the new agent to. Standard agents only.
    /// </summary>
    /// <remarks>
    /// The template's values aren't copied in: <see cref="Config"/> and <see cref="StarterPrompts"/> hold only
    /// the site's own additions, and the template's values are combined with them when the agent runs.
    /// </remarks>
    public string? TemplateId { get; init; }
}
