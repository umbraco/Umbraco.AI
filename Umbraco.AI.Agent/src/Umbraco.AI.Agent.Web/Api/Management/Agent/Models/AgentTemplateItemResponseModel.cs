namespace Umbraco.AI.Agent.Web.Api.Management.Agent.Models;

/// <summary>
/// Response model for an installed agent template.
/// </summary>
public class AgentTemplateItemResponseModel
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
    /// The surfaces an agent created from the template starts on. The site can change them.
    /// </summary>
    public IReadOnlyList<string> DefaultSurfaceIds { get; set; } = [];

    /// <summary>
    /// Problems found with the template, such as references to tools that aren't installed. A template
    /// with warnings can still be used.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; set; } = [];
}
