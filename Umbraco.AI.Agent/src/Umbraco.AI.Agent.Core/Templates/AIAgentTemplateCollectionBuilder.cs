using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// A collection builder for agent templates.
/// </summary>
/// <remarks>
/// Templates are auto-discovered via <see cref="AIAgentTemplateAttribute"/>. Use
/// <see cref="LazyCollectionBuilderBase{TBuilder,TCollection,TItem}.Add{T}"/> to add templates manually,
/// or <see cref="LazyCollectionBuilderBase{TBuilder,TCollection,TItem}.Exclude{T}"/> to exclude one.
/// </remarks>
/// <example>
/// <code>
/// // In a Composer
/// builder.AIAgentTemplates()
///     .Exclude&lt;SomeUnwantedTemplate&gt;();
/// </code>
/// </example>
public class AIAgentTemplateCollectionBuilder
    : LazyCollectionBuilderBase<AIAgentTemplateCollectionBuilder, AIAgentTemplateCollection, IAIAgentTemplate>
{
    /// <inheritdoc />
    protected override AIAgentTemplateCollectionBuilder This => this;
}
