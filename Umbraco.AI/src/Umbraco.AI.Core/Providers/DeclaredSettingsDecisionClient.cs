using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;

#pragma warning disable UMBRACOAI_DECISION // The decision capability is experimental
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Providers;

/// <summary>
/// Decision client decorator that removes the core request options the capability declares the target
/// model does not accept, before delegating to the inner client.
/// </summary>
/// <remarks>
/// The decision counterpart of <see cref="DeclaredSettingsSpeechToTextClient"/>. Unlike its siblings,
/// <see cref="DecisionOptions"/> currently exposes no strippable per-request settings (no shipped
/// provider declares any sampling-style knobs yet), so <see cref="Filter"/> is a pass-through today. It
/// still exists so
/// <see cref="AIDecisionCapabilityBase{TSettings}"/> wraps every client it builds in the same seam every
/// other capability base does, ready for the day <see cref="DecisionOptions"/> grows a field a provider
/// can decline, at which point this needs the capability/boundModelId/logger the other DeclaredSettings*
/// clients take, added back alongside that first real strippable field.
/// </remarks>
internal sealed class DeclaredSettingsDecisionClient(IDecisionClient innerClient) : DelegatingDecisionClient(innerClient)
{
    /// <inheritdoc />
    public override Task<DecisionResponse> GetDecisionAsync(
        DecisionRequest request,
        DecisionOptions? options = null,
        CancellationToken cancellationToken = default)
        => base.GetDecisionAsync(request, Filter(options), cancellationToken);

    private static DecisionOptions? Filter(DecisionOptions? options)
    {
        // Nothing on DecisionOptions is strippable yet, see remarks above.
        return options;
    }
}
