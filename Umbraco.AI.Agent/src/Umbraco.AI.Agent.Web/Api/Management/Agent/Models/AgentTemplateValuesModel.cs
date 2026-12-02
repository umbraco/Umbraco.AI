using System.Text.Json;

namespace Umbraco.AI.Agent.Web.Api.Management.Agent.Models;

/// <summary>
/// An agent template's own values, as returned with an agent linked to it. The editor shows these
/// locked, next to the agent's own additions.
/// </summary>
public class AgentTemplateValuesModel
{
    /// <summary>
    /// The unique, immutable identifier of the template.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// The display name of the template.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// An optional description of what agents created from the template do.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The optional Umbraco icon alias for the template.
    /// </summary>
    public string? Icon { get; set; }

    /// <summary>
    /// The template's instructions. The agent's own instructions are appended after these.
    /// </summary>
    public string Instructions { get; set; } = string.Empty;

    /// <summary>
    /// The tool IDs the template allows.
    /// </summary>
    public IEnumerable<string> ToolIds { get; set; } = [];

    /// <summary>
    /// The tool scope IDs the template allows.
    /// </summary>
    public IEnumerable<string> ToolScopeIds { get; set; } = [];

    /// <summary>
    /// The knowledge set IDs the template assigns.
    /// </summary>
    public IEnumerable<string> KnowledgeSetIds { get; set; } = [];

    /// <summary>
    /// The template's starter prompts, used when the agent has none of its own.
    /// </summary>
    public IEnumerable<AIStarterPromptModel> StarterPrompts { get; set; } = [];

    /// <summary>
    /// The template's output schema. When set, it's used instead of the agent's own.
    /// </summary>
    public JsonElement? OutputSchema { get; set; }
}
