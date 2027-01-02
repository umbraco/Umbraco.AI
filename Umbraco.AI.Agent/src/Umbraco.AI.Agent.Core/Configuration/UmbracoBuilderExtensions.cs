using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Agents.Selection;
using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.Agent.Core.Chat;
using Umbraco.AI.Agent.Core.Context;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Core.Guardrails;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Core.Models;
using Umbraco.AI.Agent.Core.RuntimeContext;
using Umbraco.AI.Agent.Core.Surfaces;
using Umbraco.AI.Agent.Core.Telemetry;
using Umbraco.AI.Agent.Core.Workflows;
using Umbraco.AI.Agent.Extensions;
using Umbraco.AI.Core.Chat.Middleware;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.AI.Core.UserData;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Hosting;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Infrastructure.Telemetry.Interfaces;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Core.Configuration;

/// <summary>
/// Extension methods for configuring Umbraco.AI.Agent.Core services.
/// </summary>
public static class UmbracoBuilderExtensions
{
    /// <summary>
    /// Adds Umbraco.AI.Agent core services to the builder.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The builder for chaining.</returns>
    public static IUmbracoBuilder AddUmbracoAIAgentCore(this IUmbracoBuilder builder)
    {
        // Prevent multiple registrations
        if (builder.Services.Any(x => x.ServiceType == typeof(IAIAgentService)))
        {
            return builder;
        }

        // Bind configuration
        builder.Services.Configure<AIAgentOptions>(
            builder.Config.GetSection(AIAgentOptions.SectionName));

        // Register in-memory repositories as fallback (replaced by persistence layer)
        builder.Services.AddSingleton<IAIAgentRepository, InMemoryAIAgentRepository>();

        // Register scope validator
        builder.Services.AddSingleton<AIAgentScopeValidator>();

        // Register services
        // One instance behind both: the limited IAIAgentService for request paths, and the internal
        // unrestricted reader for server-side code that runs after a run was already authorized.
        builder.Services.AddSingleton<AIAgentService>();
        builder.Services.AddSingleton<IAIAgentService>(sp => sp.GetRequiredService<AIAgentService>());
        builder.Services.AddSingleton<IAIAgentUnrestrictedReader>(sp => sp.GetRequiredService<AIAgentService>());
        builder.Services.AddSingleton<IAIAgentUnrestrictedWriter>(sp => sp.GetRequiredService<AIAgentService>());
        // Owns the selector chain so AIAgentService doesn't grow further. Depends on IAIAgentService
        // itself (for GetAgentsBySurfaceAsync) - the obsolete SelectAgentForPromptAsync proxy resolves
        // this via the static service provider instead of a constructor parameter, to avoid a cycle.
        builder.Services.AddSingleton<IAIAgentSelectionService, AIAgentSelectionService>();
        // Prevent deletion of profiles referenced by agents
        builder.AddNotificationAsyncHandler<AIProfileDeletingNotification, AIProfileDeletingAgentNotificationHandler>();

        // Register agent factory (scoped - depends on scoped IAIChatService)
        builder.Services.AddSingleton<IAIAgentFactory, AIAgentFactory>();

        // Register starter prompt suggester (backs the "Suggest starters" editor button)
        builder.Services.AddSingleton<IAIStarterPromptSuggester, AIStarterPromptSuggester>();

        // Register AG-UI services
        builder.Services.AddSingleton<IAGUIMessageConverter, AGUIMessageConverter>();
        builder.Services.AddSingleton<IAGUIToolConverter, AGUIToolConverter>();
        builder.Services.AddSingleton<IAGUIContextConverter, AGUIContextConverter>();
        // Conversation uploads are private user content, so the store is rooted under the content root
        // rather than on the media file system. The media file system lives inside the web root and is
        // served at /media, which made every upload anonymously downloadable no matter what the
        // management API allowed. Registered by factory so the path stays an implementation detail;
        // replace IAIFileStore itself to move storage elsewhere (a private blob container, say).
        builder.Services.AddSingleton<IAILegacyPublicFileCleanup, AILegacyPublicFileCleanup>();
        builder.Services.AddSingleton<IAIFileStore>(factory =>
        {
            var ioHelper = factory.GetRequiredService<IIOHelper>();
            var hostingEnvironment = factory.GetRequiredService<IHostingEnvironment>();

            // The path is content-root-relative and tilde-prefixed, so it needs Umbraco's mapper. The
            // suggested IHostEnvironment replacement does not exist in the CMS version we target.
#pragma warning disable CS0618 // MapPathContentRoot - no replacement available on this CMS version
            var rootPath = hostingEnvironment.MapPathContentRoot(Constants.SystemDirectories.ConversationFiles);
#pragma warning restore CS0618

            // PhysicalFileSystem requires a non-empty root URL, but this file system is deliberately
            // not addressable and the store never asks it for a URL.
            var fileSystem = new PhysicalFileSystem(
                ioHelper,
                hostingEnvironment,
                factory.GetRequiredService<ILogger<PhysicalFileSystem>>(),
                rootPath,
                rootUrl: "/__umbraco-ai-agent-conversation-files-not-served__");

            return new AIFileStore(
                fileSystem,
                factory.GetRequiredService<ILogger<AIFileStore>>(),
                factory.GetService<IBackOfficeSecurityAccessor>(),
                factory.GetRequiredService<AIFileThreadLifecycleProviderCollection>(),
                factory.GetRequiredService<AIFileThreadAccessProviderCollection>());
        });
        builder.Services.AddSingleton<IAGUIFileProcessor, AGUIFileProcessor>();
        builder.Services.AddTransient<IAGUIStreamingService, AGUIStreamingService>();
        builder.Services.AddRecurringBackgroundJob<AIFileCleanupBackgroundJob>();
        // Always registered, even with zero providers, so the file store can resolve the collection
        // whether or not anything (e.g. Copilot Workspace's persisted conversations) registers into it.
        builder.AIFileThreadLifecycleProviders();
        builder.AIFileThreadAccessProviders();

        // Register agent context resolver
        AddAgentContextResolver(builder.AIContextResolvers());

        // Register agent guardrail resolver (runs after profile resolver)
        builder.AIGuardrailResolvers().Append<AgentGuardrailResolver>();

        // Register surface context contributor, then the contextual-editing guidance contributor
        // (which reads the surface the former resolves — order matters).
        builder.AIRuntimeContextContributors().Append<SurfaceContextContributor>();
        builder.AIRuntimeContextContributors().Append<ContextualEditingGuidanceContributor>();

        // Register tool reordering middleware before function invocation
        // This ensures server-side tools execute before frontend tools trigger termination
        builder.AIChatMiddleware().InsertBefore<AIFunctionInvokingChatMiddleware, AIToolReorderingChatMiddleware>();

        // Register the agent system message middleware outermost (appended last), so the runtime-context
        // block lands at index 0 of history + new turn, before the context injector looks for a system
        // message to extend and before the audit log snapshots the prompt.
        builder.AIChatMiddleware().Append<AIAgentSystemMessageChatMiddleware>();

        // Register versionable entity adapters for agents
        builder.AIVersionableEntityAdapters().Add<AIAgentVersionableEntityAdapter>();

        // Auto-discover agent surfaces via [AIAgentSurface] attribute
        builder.AIAgentSurfaces()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IAIAgentSurface, AIAgentSurfaceAttribute>(cache: true));

        // onBehalfOf resolvers: empty by default, add-ons (e.g. Automate) add one per kind.
        builder.AIAgentUserGroupResolvers();
        builder.Services.AddSingleton<IAIAgentUserGroupResolutionService, AIAgentUserGroupResolutionService>();

        // Register the agent selector collection. See AddDefaultAIAgentSelectors for the order.
        AddDefaultAIAgentSelectors(builder.AIAgentSelectors());

        // Register the memory save checks. See AddDefaultAIMemorySaveChecks for the order.
        AddDefaultAIMemorySaveChecks(builder.AIMemorySaveChecks());

        // Register the memory space resolvers. The built-in user-agent fallback stays last;
        // add-ons InsertBefore it.
        AddDefaultAIMemorySpaceResolvers(builder.AIMemorySpaceResolvers());

        // Site-wide memory settings and the per-run effective memory.
        builder.AISettingsProviders().Add<AIMemorySettings>();
        AddAIMemoryServices(builder.Services);
        builder.AddNotificationAsyncHandler<UserDeletedNotification, UserDeletedMemoryHandler>();
        builder.AddNotificationAsyncHandler<AIUserDataErasingNotification, UserDataErasingMemoryHandler>();
        builder.AddNotificationAsyncHandler<AIAgentDeletedNotification, AgentDeletedMemoryHandler>();

        // Auto-discover agent workflows via [AIAgentWorkflow] attribute
        builder.AIAgentWorkflows()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IAIAgentWorkflow, AIAgentWorkflowAttribute>(cache: true));

        // Usage telemetry - contributes anonymous aggregate counts to the CMS telemetry report
        builder.Services.AddTransient<IDetailedTelemetryProvider, AIAgentUsageTelemetryProvider>();

        return builder;
    }

    /// <summary>
    /// Registers the default agent selector chain: <see cref="DecisionAgentSelector"/> before
    /// <see cref="LLMAgentSelector"/>, so the default chain is Decision (cheaper, no chat call -
    /// defers when Decision is off, has no default profile, or can't answer) then LLM.
    /// <see cref="StickyAgentSelector"/> (and any other opt-in built-in) stays unregistered until a
    /// composer explicitly inserts it.
    /// </summary>
    /// <remarks>
    /// Extracted so a test can assert on the real default registration order (not a copy of it) -
    /// see <c>AgentSelectionRegistrationTests</c>.
    /// </remarks>
    internal static void AddDefaultAIAgentSelectors(AIAgentSelectorCollectionBuilder selectors)
        => selectors.Append<DecisionAgentSelector>().Append<LLMAgentSelector>();

    /// <summary>
    /// Registers <see cref="AgentContextResolver"/> before <see cref="PersonalContextResolver"/>, so the agent's AI
    /// Contexts come ahead of the user's personal context and of the memory block (an additional resource) in the prompt.
    /// </summary>
    /// <remarks>
    /// Extracted so a test can assert on the real order - see <c>AgentContextResolverOrderTests</c>.
    /// </remarks>
    internal static void AddAgentContextResolver(AIContextResolverCollectionBuilder resolvers)
        => resolvers.InsertBefore<PersonalContextResolver, AgentContextResolver>();

    /// <summary>
    /// Registers the memory services and the factory that attaches memory to an agent run.
    /// </summary>
    /// <remarks>
    /// Extracted so a test can resolve the real registrations - see <c>AIAgentFactoryMemoryTests</c>.
    /// </remarks>
    internal static void AddAIMemoryServices(IServiceCollection services)
    {
        services.AddSingleton<IAIMemoryUserPreference, AIMemoryUserPreference>();
        services.AddSingleton<IAIEffectiveMemoryResolver, AIEffectiveMemoryResolver>();
        services.AddSingleton<IAIMemoryService, AIMemoryService>();
        services.AddSingleton<AIMemoryContextProviderFactory>();
    }

    /// <summary>
    /// Registers the default memory save checks: <see cref="AIMemoryRulesCheck"/> first, then <see cref="DecisionMemorySaveCheck"/>.
    /// </summary>
    /// <remarks>
    /// Extracted so a test can assert on the real default registration order - see
    /// <c>MemorySaveCheckRegistrationTests</c>.
    /// </remarks>
    internal static void AddDefaultAIMemorySaveChecks(AIMemorySaveCheckCollectionBuilder checks)
        => checks.Append<AIMemoryRulesCheck>().Append<DecisionMemorySaveCheck>();

    /// <summary>
    /// Registers the default memory space resolvers: just <see cref="UserAgentMemorySpaceResolver"/>, the fallback.
    /// </summary>
    /// <remarks>
    /// Extracted so a test can assert on the real default registration - see <c>MemorySpaceResolverTests</c>.
    /// </remarks>
    internal static void AddDefaultAIMemorySpaceResolvers(AIMemorySpaceResolverCollectionBuilder resolvers)
        => resolvers.Append<UserAgentMemorySpaceResolver>();
}
