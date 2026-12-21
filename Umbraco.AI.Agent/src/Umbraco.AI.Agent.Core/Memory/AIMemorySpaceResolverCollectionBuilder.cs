using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// An ordered collection builder for memory space resolvers.
/// </summary>
/// <remarks>
/// <code>
/// builder.AIMemorySpaceResolvers()
///     .InsertBefore&lt;UserAgentMemorySpaceResolver, MyResolver&gt;();
/// </code>
/// </remarks>
public class AIMemorySpaceResolverCollectionBuilder
    : OrderedCollectionBuilderBase<AIMemorySpaceResolverCollectionBuilder, AIMemorySpaceResolverCollection, IAIMemorySpaceResolver>
{
    /// <inheritdoc />
    protected override AIMemorySpaceResolverCollectionBuilder This => this;
}
