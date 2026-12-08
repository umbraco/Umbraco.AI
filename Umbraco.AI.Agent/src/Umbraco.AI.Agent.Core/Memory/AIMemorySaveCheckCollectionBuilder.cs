using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// An ordered collection builder for memory save checks.
/// </summary>
/// <remarks>
/// <code>
/// builder.AIMemorySaveChecks()
///     .Append&lt;MyCheck&gt;()
///     .InsertBefore&lt;AIMemoryRulesCheck, MyCheck&gt;();
/// </code>
/// </remarks>
public class AIMemorySaveCheckCollectionBuilder
    : OrderedCollectionBuilderBase<AIMemorySaveCheckCollectionBuilder, AIMemorySaveCheckCollection, IAIMemorySaveCheck>
{
    /// <inheritdoc />
    protected override AIMemorySaveCheckCollectionBuilder This => this;
}
