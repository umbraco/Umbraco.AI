using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Observability;

#pragma warning disable UMBRACOAI_DECISION // The decision capability is experimental
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Decision middleware that records usage analytics and audit entries for decisions, via
/// the shared <see cref="IAIOperationTracker"/>.
/// </summary>
internal sealed class AITrackingDecisionMiddleware : IAIDecisionMiddleware
{
    private readonly IAIOperationTracker _tracker;

    public AITrackingDecisionMiddleware(IAIOperationTracker tracker)
        => _tracker = tracker;

    /// <inheritdoc />
    public IDecisionClient Apply(IDecisionClient client) => new AITrackingDecisionClient(client, _tracker);
}
