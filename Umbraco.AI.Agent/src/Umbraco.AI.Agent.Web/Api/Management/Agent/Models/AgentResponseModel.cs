namespace Umbraco.AI.Agent.Web.Api.Management.Agent.Models;

/// <summary>
/// Response model for a agent.
/// </summary>
public class AgentResponseModel
{
    /// <summary>
    /// The unique identifier.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The unique alias.
    /// </summary>
    public string Alias { get; set; } = string.Empty;

    /// <summary>
    /// The display name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The type of agent ("standard" or "orchestrated").
    /// </summary>
    public string AgentType { get; set; } = string.Empty;

    /// <summary>
    /// The linked profile ID.
    /// When null, the default chat profile from Settings will be used.
    /// </summary>
    public Guid? ProfileId { get; set; }

    /// <summary>
    /// Guardrail IDs for safety and compliance checks.
    /// </summary>
    public IEnumerable<Guid> GuardrailIds { get; set; } = [];

    /// <summary>
    /// Surface IDs that categorize this agent for specific purposes.
    /// </summary>
    public IEnumerable<string> SurfaceIds { get; set; } = [];

    /// <summary>
    /// Keys of the user groups allowed to use this agent. Empty means everyone.
    /// </summary>
    public IEnumerable<Guid> AllowedUserGroupIds { get; set; } = [];

    /// <summary>
    /// Optional scope defining where this agent is available.
    /// If null, agent is available in all contexts (backwards compatible).
    /// </summary>
    public AIAgentScopeModel? Scope { get; set; }

    /// <summary>
    /// Starter prompts shown as clickable chips in an empty chat for this agent.
    /// </summary>
    public IEnumerable<AIStarterPromptModel> StarterPrompts { get; set; } = [];

    /// <summary>
    /// Type-specific configuration for this agent.
    /// </summary>
    public AgentConfigModel? Config { get; set; }

    /// <summary>
    /// The ID of the agent template the agent is linked to, or null when it isn't linked to one.
    /// </summary>
    public string? TemplateId { get; set; }

    /// <summary>
    /// Whether the agent is linked to a template: <c>none</c>, <c>linked</c>, or <c>missing</c> when the
    /// template isn't installed (the agent can't run until it is, or until the agent is detached).
    /// </summary>
    public string TemplateStatus { get; set; } = "none";

    /// <summary>
    /// The linked template's own values, shown locked in the editor. Null when the agent isn't linked
    /// or its template isn't installed.
    /// </summary>
    /// <remarks>
    /// <see cref="Config"/> and <see cref="StarterPrompts"/> hold only the site's own values.
    /// </remarks>
    public AgentTemplateValuesModel? Template { get; set; }

    /// <summary>
    /// Whether the agent is active.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// The date and time (in UTC) when the context was created.
    /// </summary>
    public DateTime DateCreated { get; set; }

    /// <summary>
    /// The date and time (in UTC) when the context was created.
    /// </summary>
    public DateTime DateModified { get; set; }

    /// <summary>
    /// The current version number of the entity.
    /// </summary>
    public int Version { get; set; }
}
