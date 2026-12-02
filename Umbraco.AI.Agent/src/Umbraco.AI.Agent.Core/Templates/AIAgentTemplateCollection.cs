using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// The agent templates installed on the site.
/// </summary>
/// <remarks>
/// Templates are auto-discovered via the <see cref="AIAgentTemplateAttribute"/>. When two templates
/// share an ID, the first one found wins and <see cref="IAIAgentTemplateValidator"/> reports the other.
/// </remarks>
public sealed class AIAgentTemplateCollection : BuilderCollectionBase<IAIAgentTemplate>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIAgentTemplateCollection"/> class.
    /// </summary>
    /// <param name="items">A factory function that returns the templates.</param>
    public AIAgentTemplateCollection(Func<IEnumerable<IAIAgentTemplate>> items)
        : base(items)
    { }

    /// <summary>
    /// Gets a template by its ID.
    /// </summary>
    /// <param name="templateId">The template ID.</param>
    /// <returns>The template, or <c>null</c> when none is installed with that ID.</returns>
    public IAIAgentTemplate? GetById(string templateId)
        => this.FirstOrDefault(t => t.Id.Equals(templateId, StringComparison.OrdinalIgnoreCase));
}
