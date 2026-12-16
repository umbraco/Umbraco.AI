using System.Text.Json;

namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// Configuration for a standard agent with instructions, context injection, and tool permissions.
/// </summary>
public sealed class AIStandardAgentConfig : IAIAgentConfig
{
    /// <summary>
    /// Context IDs assigned to this agent for AI context injection.
    /// </summary>
    public IReadOnlyList<Guid> ContextIds { get; set; } = [];

    /// <summary>
    /// IDs of the knowledge sets this agent can look up. Knowledge sets are opt-in: an agent with an
    /// empty list gets no knowledge set content.
    /// </summary>
    public IReadOnlyList<string> KnowledgeSetIds { get; set; } = [];

    /// <summary>
    /// Instructions that define how the agent behaves.
    /// </summary>
    public string? Instructions { get; set; }

    /// <summary>
    /// Tool IDs explicitly allowed for this agent.
    /// Empty list means no specific tools are allowed (only scopes apply).
    /// </summary>
    public IReadOnlyList<string> AllowedToolIds { get; set; } = [];

    /// <summary>
    /// Tool scopes allowed for this agent.
    /// Tools matching these scopes will be included automatically.
    /// </summary>
    public IReadOnlyList<string> AllowedToolScopeIds { get; set; } = [];

    /// <summary>
    /// Optional JSON Schema that constrains the agent's output to a specific structure.
    /// When set, the agent's responses will conform to this schema (structured output).
    /// </summary>
    public JsonElement? OutputSchema { get; set; }

    /// <summary>
    /// How much of a user's memory this agent uses. Defaults to <see cref="AIAgentMemoryMode.Off"/>,
    /// which is also what a config saved without the value reads as.
    /// </summary>
    public AIAgentMemoryMode MemoryMode { get; set; } = AIAgentMemoryMode.Off;

    /// <summary>
    /// Whether the signed-in user's personal context (their picked AI Contexts and own resources) is added to
    /// this agent's runs. Defaults to <c>true</c>, which is also what a config saved without the value reads as.
    /// </summary>
    public bool IncludePersonalContext { get; set; } = true;

    /// <summary>
    /// User group-specific permission overrides.
    /// Dictionary key is UserGroupId (Guid).
    /// </summary>
    public IReadOnlyDictionary<Guid, AIAgentUserGroupPermissions> UserGroupPermissions { get; set; }
        = new Dictionary<Guid, AIAgentUserGroupPermissions>();
}
