namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// Whether an agent is linked to an agent template, and whether that template is installed.
/// </summary>
public enum AIAgentTemplateStatus
{
    /// <summary>
    /// The agent isn't linked to a template.
    /// </summary>
    None = 0,

    /// <summary>
    /// The agent is linked to a template that's installed.
    /// </summary>
    Linked = 1,

    /// <summary>
    /// The agent is linked to a template that isn't installed, for example because the package that
    /// shipped it was removed.
    /// </summary>
    Missing = 2,
}
