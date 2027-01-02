using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Agent.Core.FileStore;

/// <summary>
/// Collection of registered <see cref="IAIFileThreadAccessProvider"/>s.
/// </summary>
public sealed class AIFileThreadAccessProviderCollection : BuilderCollectionBase<IAIFileThreadAccessProvider>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIFileThreadAccessProviderCollection"/> class.
    /// </summary>
    /// <param name="items">A factory function that returns the provider instances.</param>
    public AIFileThreadAccessProviderCollection(Func<IEnumerable<IAIFileThreadAccessProvider>> items)
        : base(items)
    { }
}
