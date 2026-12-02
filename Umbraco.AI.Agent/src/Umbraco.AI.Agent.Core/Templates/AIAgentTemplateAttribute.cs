namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// Marks an <see cref="IAIAgentTemplate"/> implementation for auto-discovery.
/// </summary>
/// <example>
/// <code>
/// [AIAgentTemplate("umbraco-seo-reviewer", "SEO Reviewer", Icon = "icon-search")]
/// public class SeoReviewerTemplate : AIAgentTemplateBase { }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class AIAgentTemplateAttribute : Attribute
{
    /// <summary>
    /// Gets the unique, immutable identifier of the template.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the display name of the template.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets or sets an optional description of what agents created from the template do.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets the optional Umbraco icon alias for the template.
    /// </summary>
    public string? Icon { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="AIAgentTemplateAttribute"/> class.
    /// </summary>
    /// <param name="id">The unique, immutable identifier of the template.</param>
    /// <param name="name">The display name of the template.</param>
    public AIAgentTemplateAttribute(string id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id;
        Name = name;
    }
}
