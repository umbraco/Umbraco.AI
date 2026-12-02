namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// Checks installed agent templates for problems, such as references to tools or knowledge sets that
/// aren't installed.
/// </summary>
/// <remarks>
/// Problems are warnings, not errors: a template with warnings can still be used, and anything it
/// references that's missing is skipped when the agent runs. Warnings are logged once at startup and
/// shown in the template list in the backoffice.
/// </remarks>
public interface IAIAgentTemplateValidator
{
    /// <summary>
    /// Gets the warnings for a template.
    /// </summary>
    /// <param name="template">The template to check.</param>
    /// <returns>The warnings, or an empty list when the template has none.</returns>
    IReadOnlyList<string> GetWarnings(IAIAgentTemplate template);
}
