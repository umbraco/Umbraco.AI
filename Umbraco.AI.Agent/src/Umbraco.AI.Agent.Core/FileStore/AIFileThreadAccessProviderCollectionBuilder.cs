using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Agent.Core.FileStore;

/// <summary>
/// An ordered collection builder for AI file thread access providers.
/// </summary>
/// <remarks>
/// Always registered by <c>AddUmbracoAIAgentCore</c>, even with zero providers, so the file store can
/// resolve the collection whether or not anything registers into it.
/// </remarks>
public sealed class AIFileThreadAccessProviderCollectionBuilder
    : OrderedCollectionBuilderBase<AIFileThreadAccessProviderCollectionBuilder, AIFileThreadAccessProviderCollection, IAIFileThreadAccessProvider>
{
    /// <inheritdoc />
    protected override AIFileThreadAccessProviderCollectionBuilder This => this;
}
