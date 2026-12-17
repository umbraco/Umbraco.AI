using System.Diagnostics;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.Events;

#pragma warning disable UMBRACOAI_DECISION // Implements the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

internal sealed class AIDecisionService : IAIDecisionService
{
    private readonly IAIProfileService _profileService;
    private readonly IAIDecisionClientFactory _clientFactory;
    private readonly IEventAggregator _eventAggregator;
    private readonly IAIRuntimeContextAccessor _contextAccessor;
    private readonly IAIRuntimeContextScopeProvider _scopeProvider;
    private readonly AIRuntimeContextContributorCollection _contributors;
    private readonly IAIExperimentalFeatures _experimentalFeatures;

    public AIDecisionService(
        IAIProfileService profileService,
        IAIDecisionClientFactory clientFactory,
        IEventAggregator eventAggregator,
        IAIRuntimeContextAccessor contextAccessor,
        IAIRuntimeContextScopeProvider scopeProvider,
        AIRuntimeContextContributorCollection contributors,
        IAIExperimentalFeatures experimentalFeatures)
    {
        _profileService = profileService;
        _clientFactory = clientFactory;
        _eventAggregator = eventAggregator;
        _contextAccessor = contextAccessor;
        _scopeProvider = scopeProvider;
        _contributors = contributors;
        _experimentalFeatures = experimentalFeatures;
    }

    public async Task<DecisionResponse> GetDecisionAsync(
        Action<AIDecisionBuilder> configure,
        DecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ArgumentNullException.ThrowIfNull(request);
        EnsureEnabled();

        var builder = BuildDecision(configure);

        // Pass-through mode: skip notifications and duration tracking.
        // The parent feature handles its own observability.
        if (builder.IsPassThrough)
        {
            return await ExecuteDecisionAsync(builder, request, cancellationToken);
        }

        // Publish executing notification
        var eventMessages = new EventMessages();
        var executingNotification = new AIDecisionExecutingNotification(
            builder.Id, builder.Alias!, builder.Name, builder.ProfileId, eventMessages);
        await _eventAggregator.PublishAsync(executingNotification, cancellationToken);

        if (executingNotification.Cancel)
        {
            var errorMessages = string.Join("; ", eventMessages.GetAll().Select(m => m.Message));
            throw new InvalidOperationException($"Inline decision execution cancelled: {errorMessages}");
        }

        var stopwatch = Stopwatch.StartNew();
        var isSuccess = false;

        try
        {
            var response = await ExecuteDecisionAsync(builder, request, cancellationToken);
            isSuccess = true;
            return response;
        }
        finally
        {
            var executedNotification = new AIDecisionExecutedNotification(
                builder.Id, builder.Alias!, builder.Name, builder.ProfileId,
                stopwatch.Elapsed, isSuccess, eventMessages);
            await _eventAggregator.PublishAsync(executedNotification, cancellationToken);
        }
    }

    public async Task<IDecisionClient> CreateDecisionClientAsync(
        Action<AIDecisionBuilder> configure,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configure);
        EnsureEnabled();

        var builder = BuildDecision(configure);

        return await CreateScopedClientAsync(builder, cancellationToken);
    }

    private async Task<DecisionResponse> ExecuteDecisionAsync(
        AIDecisionBuilder builder,
        DecisionRequest request,
        CancellationToken cancellationToken)
    {
        using var client = await CreateScopedClientAsync(builder, cancellationToken);
        return await client.GetDecisionAsync(request, options: null, cancellationToken);
    }

    /// <summary>
    /// Resolves the builder's profile and builds its client through the factory, wrapped in a
    /// <see cref="ScopedInlineDecisionClient"/> for per-call scope management and inline decision metadata.
    /// </summary>
    private async Task<IDecisionClient> CreateScopedClientAsync(AIDecisionBuilder builder, CancellationToken cancellationToken)
    {
        var profile = await ResolveProfileAsync(builder.ProfileId, builder.ProfileAlias, cancellationToken);
        var innerClient = await _clientFactory.CreateClientAsync(profile, cancellationToken);

        return new ScopedInlineDecisionClient(innerClient, builder, _contextAccessor, _scopeProvider, _contributors);
    }

    /// <summary>
    /// The service is registered unconditionally (the experimental gate lives only in
    /// <see cref="IAIExperimentalFeatures"/>), so every public path refuses here while the flag is off —
    /// before any profile lookup, notification or provider call.
    /// </summary>
    private void EnsureEnabled()
    {
        if (!_experimentalFeatures.IsCapabilityEnabled(AICapability.Decision))
        {
            throw new InvalidOperationException(
                "Decision is turned off. Set Umbraco:AI:Experimental:Decision to true to use it.");
        }
    }

    private static AIDecisionBuilder BuildDecision(Action<AIDecisionBuilder> configure)
    {
        var builder = new AIDecisionBuilder();
        configure(builder);
        builder.Validate();
        return builder;
    }

    private async Task<AIProfile> ResolveProfileAsync(Guid? profileId, string? profileAlias, CancellationToken cancellationToken)
    {
        // Resolve alias to ID if needed
        if (!profileId.HasValue && !string.IsNullOrWhiteSpace(profileAlias))
        {
            profileId = await _profileService.GetProfileIdByAliasAsync(profileAlias, cancellationToken);
        }

        var profile = profileId.HasValue
            ? await _profileService.GetProfileAsync(profileId.Value, cancellationToken)
            : await _profileService.GetDefaultProfileAsync(AICapability.Decision, cancellationToken);

        if (profile is null)
        {
            throw new InvalidOperationException($"AI profile with ID '{profileId}' not found.");
        }

        EnsureProfileSupportsDecision(profile);
        return profile;
    }

    private static void EnsureProfileSupportsDecision(AIProfile profile)
    {
        if (profile.Capability != AICapability.Decision)
        {
            throw new InvalidOperationException($"The profile '{profile.Name}' does not support decision capability.");
        }
    }
}
