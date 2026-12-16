using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;

#pragma warning disable UMBRACOAI_DECISION // The decision capability is experimental
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Providers;

/// <summary>
/// Decision client decorator that applies provider-declared capability settings onto each request's
/// <see cref="DecisionOptions"/> before delegating to the inner client.
/// </summary>
/// <remarks>
/// Created by <see cref="AIDecisionCapabilityBase{TSettings, TCapabilitySettings}"/> with the resolved,
/// typed capability settings baked in. The caller's <see cref="DecisionOptions"/> instance is never
/// mutated; a per-request copy is used.
/// </remarks>
/// <typeparam name="TCapabilitySettings">The provider-declared capability settings type.</typeparam>
internal sealed class CapabilitySettingsDecisionClient<TCapabilitySettings> : DelegatingDecisionClient
    where TCapabilitySettings : class
{
    private readonly TCapabilitySettings _capabilitySettings;
    private readonly string? _boundModelId;
    private readonly Action<TCapabilitySettings, string?, DecisionOptions> _apply;

    public CapabilitySettingsDecisionClient(
        IDecisionClient innerClient,
        TCapabilitySettings capabilitySettings,
        string? boundModelId,
        Action<TCapabilitySettings, string?, DecisionOptions> apply)
        : base(innerClient)
    {
        _capabilitySettings = capabilitySettings;
        _boundModelId = boundModelId;
        _apply = apply;
    }

    /// <inheritdoc />
    public override Task<DecisionResponse> GetDecisionAsync(
        DecisionRequest request,
        DecisionOptions? options = null,
        CancellationToken cancellationToken = default)
        => base.GetDecisionAsync(request, Apply(options), cancellationToken);

    private DecisionOptions Apply(DecisionOptions? options)
    {
        // Clone so the caller's options instance is never mutated.
        var effective = options?.Clone() ?? new DecisionOptions();

        // Resolve the model the request will actually run against so the provider can gate settings the
        // model rejects, falling back to the model the client was created for.
        _apply(_capabilitySettings, effective.ModelId ?? _boundModelId, effective);
        return effective;
    }
}
