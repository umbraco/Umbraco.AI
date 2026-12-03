using System.Runtime.CompilerServices;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Scopes;

namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// Default <see cref="IAIAgentTemplateValidator"/>. Templates are code, so each one's warnings are
/// worked out once and cached for the life of the application.
/// </summary>
internal sealed class AIAgentTemplateValidator : IAIAgentTemplateValidator
{
    private readonly AIAgentTemplateCollection _templates;
    private readonly AIToolCollection _tools;
    private readonly AIToolScopeCollection _toolScopes;
    private readonly AIKnowledgeSetCollection _knowledgeSets;
    private readonly ConditionalWeakTable<IAIAgentTemplate, IReadOnlyList<string>> _cache = new();

    public AIAgentTemplateValidator(
        AIAgentTemplateCollection templates,
        AIToolCollection tools,
        AIToolScopeCollection toolScopes,
        AIKnowledgeSetCollection knowledgeSets)
    {
        _templates = templates;
        _tools = tools;
        _toolScopes = toolScopes;
        _knowledgeSets = knowledgeSets;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetWarnings(IAIAgentTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        return _cache.GetValue(template, Validate);
    }

    private IReadOnlyList<string> Validate(IAIAgentTemplate template)
    {
        var warnings = new List<string>();

        var winner = _templates.GetById(template.Id);
        if (winner is not null && !ReferenceEquals(winner, template))
        {
            warnings.Add(
                $"Another template ({winner.GetType().FullName}) has the same ID '{template.Id}' and is used instead.");
        }

        if (string.IsNullOrWhiteSpace(template.Instructions))
        {
            warnings.Add("The template has no instructions.");
        }

        foreach (var toolId in template.ToolIds.Where(id => _tools.GetById(id) is null))
        {
            warnings.Add($"Tool '{toolId}' isn't installed.");
        }

        foreach (var scopeId in template.ToolScopeIds.Where(id => !_toolScopes.Exists(id)))
        {
            warnings.Add($"Tool scope '{scopeId}' isn't installed.");
        }

        foreach (var setId in template.KnowledgeSetIds.Where(id => _knowledgeSets.GetById(id) is null))
        {
            warnings.Add($"Knowledge set '{setId}' isn't installed.");
        }

        if (template.StarterPrompts.Count > AIAgentService.MaxStarterPrompts)
        {
            warnings.Add(
                $"The template has {template.StarterPrompts.Count} starter prompts; only the first {AIAgentService.MaxStarterPrompts} are used.");
        }

        if (template.StarterPrompts.Any(p => p.Prompt.Length > AIAgentService.MaxStarterPromptLength))
        {
            warnings.Add(
                $"A starter prompt is longer than {AIAgentService.MaxStarterPromptLength} characters, so it isn't used.");
        }

        return warnings;
    }
}
