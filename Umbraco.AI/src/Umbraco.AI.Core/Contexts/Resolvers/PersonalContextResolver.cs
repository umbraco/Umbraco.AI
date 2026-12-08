using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Settings;

namespace Umbraco.AI.Core.Contexts.Resolvers;

/// <summary>
/// Resolves the signed-in backoffice user's personal context: the AI Contexts they picked and
/// their own resources.
/// </summary>
/// <remarks>
/// A no-op unless the caller sets <see cref="Constants.ContextKeys.IncludePersonalContext"/> and a
/// backoffice user is signed in, and always a no-op for runs flagged with
/// <see cref="Constants.ContextKeys.UnattendedRun"/>. Resources keep their ids, so a context the
/// profile or agent already resolved is loaded once by the resolution service. The user's own
/// resources must never share an id with a context resource (the save refuses it), since a later
/// resolver's resource replaces an earlier one with the same id.
/// </remarks>
internal sealed class PersonalContextResolver : IAIContextResolver
{
    private const string PersonalContextName = "Personal context";
    private const string PersonalContextDescription = "The signed-in user's own notes on how they like to work";

    private readonly IAIRuntimeContextAccessor _runtimeContextAccessor;
    private readonly IAIContextService _contextService;
    private readonly IAIPersonalContextService _personalContextService;
    private readonly IAISettingsService _settingsService;

    /// <summary>
    /// Initializes a new instance of the <see cref="PersonalContextResolver"/> class.
    /// </summary>
    /// <param name="runtimeContextAccessor">The runtime context accessor.</param>
    /// <param name="contextService">The context service.</param>
    /// <param name="personalContextService">The personal context service.</param>
    /// <param name="settingsService">The settings service, read for the site-wide on/off switch.</param>
    public PersonalContextResolver(
        IAIRuntimeContextAccessor runtimeContextAccessor,
        IAIContextService contextService,
        IAIPersonalContextService personalContextService,
        IAISettingsService settingsService)
    {
        _runtimeContextAccessor = runtimeContextAccessor;
        _contextService = contextService;
        _personalContextService = personalContextService;
        _settingsService = settingsService;
    }

    /// <inheritdoc />
    public async Task<AIContextResolverResult> ResolveAsync(CancellationToken cancellationToken = default)
    {
        var runtimeContext = _runtimeContextAccessor.Context;
        if (runtimeContext is null
            || !runtimeContext.GetValue<bool>(Constants.ContextKeys.IncludePersonalContext)
            || runtimeContext.GetValue<bool>(Constants.ContextKeys.UnattendedRun))
        {
            return AIContextResolverResult.Empty;
        }

        var settings = await _settingsService.GetSettingsAsync(cancellationToken);
        if (!settings.PersonalContextEnabled)
        {
            return AIContextResolverResult.Empty;
        }

        var personal = await _personalContextService.GetPersonalContextAsync(cancellationToken);
        if (personal is null)
        {
            return AIContextResolverResult.Empty;
        }

        var resources = new List<AIContextResolverResource>();
        var sources = new List<AIContextResolverSource>();

        foreach (var contextId in personal.ContextIds)
        {
            var context = await _contextService.GetContextAsync(contextId, cancellationToken);
            if (context is null)
            {
                continue;
            }

            sources.Add(new AIContextResolverSource(null, context.Name));

            foreach (var resource in context.Resources.OrderBy(r => r.SortOrder))
            {
                resources.Add(ToResolverResource(resource, context.Name));
            }
        }

        if (personal.Resources.Count > 0)
        {
            sources.Add(new AIContextResolverSource(null, PersonalContextName));

            foreach (var resource in personal.Resources.OrderBy(r => r.SortOrder))
            {
                resources.Add(ToResolverResource(resource, PersonalContextName, PersonalContextDescription));
            }
        }

        return new AIContextResolverResult
        {
            Resources = resources,
            Sources = sources
        };
    }

    private static AIContextResolverResource ToResolverResource(AIContextResource resource, string contextName, string? contextDescription = null)
        => new()
        {
            Id = resource.Id,
            ResourceTypeId = resource.ResourceTypeId,
            Name = resource.Name,
            Description = resource.Description,
            Settings = resource.Settings,
            InjectionMode = resource.InjectionMode,
            ContextName = contextName,
            ContextDescription = contextDescription
        };
}
