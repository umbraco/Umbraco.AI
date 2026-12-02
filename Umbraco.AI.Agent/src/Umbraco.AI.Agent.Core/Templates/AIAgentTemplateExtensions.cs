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
}
