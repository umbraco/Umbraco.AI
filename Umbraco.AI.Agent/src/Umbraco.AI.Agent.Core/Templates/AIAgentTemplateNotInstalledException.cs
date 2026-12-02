namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// Thrown when an agent refers to an agent template that isn't installed.
/// </summary>
public sealed class AIAgentTemplateNotInstalledException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIAgentTemplateNotInstalledException"/> class.
    /// </summary>
    /// <param name="templateId">The ID of the template that isn't installed.</param>
    public AIAgentTemplateNotInstalledException(string templateId)
        : base($"The agent template '{templateId}' isn't installed.")
        => TemplateId = templateId;

    /// <summary>
    /// Gets the ID of the template that isn't installed.
    /// </summary>
    public string TemplateId { get; }
}
