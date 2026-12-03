namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// The wording of the refusal for an agent whose template isn't installed, so every endpoint that returns it
/// says the same thing.
/// </summary>
internal static class AIAgentTemplateNotInstalledProblem
{
    /// <summary>
    /// The problem title.
    /// </summary>
    public const string Title = "Agent template not installed";

    /// <summary>
    /// The problem detail.
    /// </summary>
    public const string Detail =
        "The agent is linked to a template that isn't installed, so it can't run. "
        + "Install the package that provides the template, or detach the agent from it.";
}
