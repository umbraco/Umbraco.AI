using System.Text.Json;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// A code-defined blueprint for an agent set up for a specific job, such as an SEO reviewer, shipped
/// in a package.
/// </summary>
/// <remarks>
/// <para>
/// A site creates an ordinary agent from a template. That agent stays linked to the template: the
/// template's instructions, tools, knowledge sets, starter prompts and output schema are combined
/// with the site's own additions each time the agent runs, so a package upgrade reaches every agent
/// created from it.
/// </para>
/// <para>
/// Templates are discovered via the <see cref="AIAgentTemplateAttribute"/> and registered in the
/// <see cref="AIAgentTemplateCollection"/>. Implementations typically derive from
/// <see cref="AIAgentTemplateBase"/>.
/// </para>
/// <para>
/// A template can't carry contexts or guardrails: both are site data with site-specific IDs. Ship
/// background knowledge as an <c>IAIKnowledgeSet</c> and list it in <see cref="KnowledgeSetIds"/>.
/// </para>
/// </remarks>
public interface IAIAgentTemplate : IDiscoverable
{
    /// <summary>
    /// Gets the unique, immutable identifier of the template, e.g. <c>umbraco-seo-reviewer</c>.
    /// </summary>
    /// <remarks>
    /// Agents created from the template store this ID. Changing it in a later package version leaves
    /// those agents without a template.
    /// </remarks>
    string Id { get; }

    /// <summary>
    /// Gets the display name of the template.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets an optional description of what agents created from the template do.
    /// </summary>
    string? Description { get; }

    /// <summary>
    /// Gets the optional Umbraco icon alias for the template.
    /// </summary>
    string? Icon { get; }

    /// <summary>
    /// Gets the instructions, as markdown, that define how the agent behaves.
    /// </summary>
    /// <remarks>
    /// Instructions the site adds are appended after these.
    /// </remarks>
    string Instructions { get; }

    /// <summary>
    /// Gets the IDs of the tools the agent may use.
    /// </summary>
    IReadOnlyList<string> ToolIds { get; }

    /// <summary>
    /// Gets the IDs of the tool scopes the agent may use.
    /// </summary>
    IReadOnlyList<string> ToolScopeIds { get; }

    /// <summary>
    /// Gets the IDs of the knowledge sets the agent may read.
    /// </summary>
    IReadOnlyList<string> KnowledgeSetIds { get; }

    /// <summary>
    /// Gets the starter prompts shown in an empty chat. At most four.
    /// </summary>
    /// <remarks>
    /// If the site sets its own starter prompts, they replace these.
    /// </remarks>
    IReadOnlyList<AIStarterPrompt> StarterPrompts { get; }

    /// <summary>
    /// Gets an optional JSON Schema that constrains the agent's output.
    /// </summary>
    /// <remarks>
    /// When set, the site can't change it while the agent is linked to the template.
    /// </remarks>
    JsonElement? OutputSchema { get; }

    /// <summary>
    /// Gets the surfaces an agent starts with when it's created from the template.
    /// </summary>
    /// <remarks>
    /// Unlike the other values, these are copied into the agent once, when it's created, and are the
    /// site's to change from then on.
    /// </remarks>
    IReadOnlyList<string> DefaultSurfaceIds { get; }
}
