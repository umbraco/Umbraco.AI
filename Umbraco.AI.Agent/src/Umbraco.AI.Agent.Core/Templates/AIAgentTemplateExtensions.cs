using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Templates;

namespace Umbraco.AI.Agent.Extensions;

/// <summary>
/// Extension methods for agents linked to an <see cref="IAIAgentTemplate"/>.
/// </summary>
public static class AIAgentTemplateExtensions
{
    /// <summary>
    /// Gets the template an agent is linked to.
    /// </summary>
    /// <param name="agent">The agent.</param>
    /// <param name="templates">The installed templates.</param>
    /// <returns>The template, or <c>null</c> when the agent isn't linked or its template isn't installed.</returns>
    public static IAIAgentTemplate? GetTemplate(this AIAgent agent, AIAgentTemplateCollection templates)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(templates);

        return string.IsNullOrEmpty(agent.TemplateId) ? null : templates.GetById(agent.TemplateId);
    }

    /// <summary>
    /// Gets whether an agent is linked to a template, and whether that template is installed.
    /// </summary>
    /// <param name="agent">The agent.</param>
    /// <param name="templates">The installed templates.</param>
    /// <returns>The agent's template status.</returns>
    public static AIAgentTemplateStatus GetTemplateStatus(this AIAgent agent, AIAgentTemplateCollection templates)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(templates);

        if (string.IsNullOrEmpty(agent.TemplateId))
        {
            return AIAgentTemplateStatus.None;
        }

        return templates.GetById(agent.TemplateId) is null
            ? AIAgentTemplateStatus.Missing
            : AIAgentTemplateStatus.Linked;
    }

    /// <summary>
    /// Gets the standard config an agent runs with: its own config combined with its template's values.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The template's instructions come first, followed by a blank line and the site's own instructions.
    /// Tool IDs, tool scopes and knowledge sets are the template's followed by the site's, without duplicates.
    /// The template's output schema is used when it defines one. Everything else is the site's.
    /// </para>
    /// <para>
    /// Always returns a new config, and never changes the agent. For an agent that isn't linked, or whose
    /// template isn't installed, the returned config holds just the agent's own values.
    /// </para>
    /// </remarks>
    /// <param name="agent">The agent.</param>
    /// <param name="templates">The installed templates.</param>
    /// <returns>The effective config, or <c>null</c> when the agent isn't a standard agent.</returns>
    public static AIStandardAgentConfig? GetEffectiveStandardConfig(this AIAgent agent, AIAgentTemplateCollection templates)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(templates);

        if (agent.GetStandardConfig() is not { } config)
        {
            return null;
        }

        var template = agent.GetTemplate(templates);

        return new AIStandardAgentConfig
        {
            ContextIds = config.ContextIds,
            UserGroupPermissions = config.UserGroupPermissions,
            Instructions = CombineInstructions(template?.Instructions, config.Instructions),
            AllowedToolIds = Union(template?.ToolIds, config.AllowedToolIds),
            AllowedToolScopeIds = Union(template?.ToolScopeIds, config.AllowedToolScopeIds),
            KnowledgeSetIds = Union(template?.KnowledgeSetIds, config.KnowledgeSetIds),
            OutputSchema = template?.OutputSchema ?? config.OutputSchema,
        };
    }

    /// <summary>
    /// Gets the starter prompts a chat surface shows for an agent: the site's own prompts if it has any,
    /// otherwise its template's.
    /// </summary>
    /// <remarks>
    /// A template's prompts are held to the same limits as an agent's own: prompts that are too long are left
    /// out, and only the first ones up to the limit are used. The template validator warns about both.
    /// </remarks>
    /// <param name="agent">The agent.</param>
    /// <param name="templates">The installed templates.</param>
    /// <returns>The effective starter prompts.</returns>
    public static IReadOnlyList<AIStarterPrompt> GetEffectiveStarterPrompts(this AIAgent agent, AIAgentTemplateCollection templates)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(templates);

        if (agent.StarterPrompts.Count > 0)
        {
            return agent.StarterPrompts;
        }

        if (agent.GetTemplate(templates) is not { } template)
        {
            return agent.StarterPrompts;
        }

        return template.StarterPrompts
            .Where(p => p.Prompt.Length <= AIAgentService.MaxStarterPromptLength)
            .Take(AIAgentService.MaxStarterPrompts)
            .ToList();
    }

    private static string? CombineInstructions(string? templateInstructions, string? siteInstructions)
    {
        if (string.IsNullOrWhiteSpace(templateInstructions))
        {
            return siteInstructions;
        }

        if (string.IsNullOrWhiteSpace(siteInstructions))
        {
            return templateInstructions;
        }

        return templateInstructions.TrimEnd() + "\n\n" + siteInstructions.TrimStart();
    }

    private static IReadOnlyList<string> Union(IReadOnlyList<string>? templateItems, IReadOnlyList<string> siteItems)
    {
        if (templateItems is null || templateItems.Count == 0)
        {
            return siteItems;
        }

        return templateItems.Concat(siteItems).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
