using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Validation.AspNetCore;
using Umbraco.AI.Core.Analytics;
using Umbraco.AI.Core.Analytics.Usage;
using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.UserData;
using Umbraco.AI.Core.Guardrails.Evaluators;
using Umbraco.AI.Core.Guardrails.Middleware;
using Umbraco.AI.Core.Guardrails.Resolvers;
using Umbraco.AI.Core.Connections;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Extraction;
using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.AI.Core.Contexts.Middleware;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.FileProcessing;
using Umbraco.AI.Core.ImageGeneration;
using Umbraco.AI.Core.Media;
using Umbraco.AI.Core.Embeddings;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.EntityAdapter.Adapters;
using Umbraco.AI.Core.AuditLog;
using Umbraco.AI.Core.Chat.Middleware;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Observability;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.PropertyValueOperations;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Core.SpeechToText;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.RuntimeContext.Contributors;
using Umbraco.AI.Core.RuntimeContext.Middleware;
using Umbraco.AI.Core.Security;
using Umbraco.AI.Core.TaskQueue;
using Umbraco.AI.Core.Telemetry;
using Umbraco.AI.Core.Tests;
using Umbraco.AI.Core.Tests.Graders;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.AI.Core.Tools.Web;
using Umbraco.AI.Core.Media;
using Umbraco.AI.Core.Versioning;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Infrastructure.Telemetry.Interfaces;
using Umbraco.Extensions;

#pragma warning disable UMBRACOAI_IMAGEGEN // Registers the experimental image-generation services and middleware
#pragma warning disable UMBRACOAI_DECISION // Registers the experimental decision services and middleware
#pragma warning disable UMBRACOAI_EXTRACTION // Registers the experimental extraction services and middleware

namespace Umbraco.AI.Extensions;

/// <summary>
/// Extension methods for <see cref="IUmbracoBuilder"/> for AI services registration.
/// </summary>
public static partial class UmbracoBuilderExtensions
{
    internal static IUmbracoBuilder AddUmbracoAICore(this IUmbracoBuilder builder)
    {
        var services = builder.Services;
        var config = builder.Config;

        // Prevent multiple registrations
        if (services.Any(x => x.ServiceType == typeof(AIProviderCollection)))
            return builder;

        // Bind AIOptions from "Umbraco:AI" section
        services.Configure<AIOptions>(config.GetSection("Umbraco:AI"));

        // Bind AIAuditLogOptions from "Umbraco:AI:AuditLog" section
        services.Configure<AIAuditLogOptions>(config.GetSection("Umbraco:AI:AuditLog"));

        // Bind AIAnalyticsOptions from "Umbraco:AI:Analytics" section
        services.Configure<AIAnalyticsOptions>(config.GetSection("Umbraco:AI:Analytics"));

        // Bind AIMediaOptions from "Umbraco:AI:Media" section
        services.Configure<AIMediaOptions>(config.GetSection("Umbraco:AI:Media"));

        // Bind AIMediaTextOptions from "Umbraco:AI:MediaText" section
        services.Configure<AIMediaTextOptions>(config.GetSection("Umbraco:AI:MediaText"));

        // Bind AIContextOptions from "Umbraco:AI:Contexts" section
        services.Configure<AIContextOptions>(config.GetSection("Umbraco:AI:Contexts"));

        // Bind AIUsageTelemetryOptions from "Umbraco:AI:Telemetry" section
        services.Configure<AIUsageTelemetryOptions>(config.GetSection("Umbraco:AI:Telemetry"));

        // Bind AIExperimentalOptions from "Umbraco:AI:Experimental" section
        services.Configure<AIExperimentalOptions>(config.GetSection("Umbraco:AI:Experimental"));

        // Experimental feature gate (single chokepoint for capability availability)
        services.AddSingleton<IAIExperimentalFeatures, AIExperimentalFeatures>();

        // Usage telemetry - contributes anonymous aggregate counts to the CMS telemetry report
        // (only sent at CMS TelemetryLevel.Detailed; suppressed via Umbraco:AI:Telemetry:Enabled)
        services.AddTransient<IDetailedTelemetryProvider, AIUsageTelemetryProvider>();
        services.AddTransient<IDetailedTelemetryProvider, AIExtensionUsageTelemetryProvider>();

        // Security infrastructure
        services.AddSingleton<IAISensitiveFieldProtector, AISensitiveFieldProtector>();
        services.AddSingleton<IAIPermissionService, AIPermissionService>();

        // Provider infrastructure
        services.AddSingleton<IAICapabilityFactory, AICapabilityFactory>();
        services.AddSingleton<IAIEditableModelSchemaBuilder, AIEditableModelSchemaBuilder>();
        services.AddSingleton<IAIEditableModelSerializer, AIEditableModelSerializer>();
        services.AddSingleton<IAIProviderInfrastructure, AIProviderInfrastructure>();

        // Auto-discover providers using TypeLoader (uses Umbraco's cached, efficient type discovery)
        builder.AIProviders()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IAIProvider, AIProviderAttribute>(cache: true));

        // Initialize middleware collection builders with default middleware
        // Use AIChatMiddleware() and AIEmbeddingMiddleware() extension methods to add/remove middleware in Composers
        // Middleware is applied in order: first = innermost (closest to provider), last = outermost
        // File processing handlers (extensible - add custom handlers via AIFileProcessingHandlers())
        builder.AIFileProcessingHandlers()
            .Append<OpenXmlFileProcessingHandler>()
            .Append<PdfFileProcessingHandler>()
            .Append<PlainTextFileProcessingHandler>()
            .Append<AudioTranscriptionFileProcessingHandler>();

        builder.AIChatMiddleware()
            .Append<AIOpenTelemetryChatMiddleware>()          // OpenTelemetry tracing + metrics (innermost - zero cost when unconfigured)
            .Append<AIFileProcessingChatMiddleware>()         // File processing (converts Office docs to text, before options override)
            .Append<AIChatOptionsOverrideChatMiddleware>()    // ChatOptions override from runtime context (before function invoking)
            .Append<AIRuntimeContextInjectingChatMiddleware>()  // Multimodal injection (before function invoking)
            .Append<AIFunctionInvokingChatMiddleware>()  // Function/tool invocation
            .Append<AIGuardrailChatMiddleware>()         // Guardrail evaluation (pre/post-generate)
            .Append<AITrackingChatMiddleware>()          // Usage analytics + audit logging (via IAIOperationTracker)
            .Append<AIContextInjectingChatMiddleware>()  // Context injection
            .Append<AIProfileSystemPromptChatMiddleware>(); // Profile system prompt (outermost: fixed text first keeps the provider cache prefix stable)

        builder.AIEmbeddingMiddleware()
            .Append<AIOpenTelemetryEmbeddingMiddleware>()   // OpenTelemetry tracing + metrics (innermost - zero cost when unconfigured)
            .Append<AITrackingEmbeddingMiddleware>();       // Usage analytics + audit logging (via IAIOperationTracker)

        builder.AISpeechToTextMiddleware()
            .Append<AIOpenTelemetrySpeechToTextMiddleware>()          // OpenTelemetry tracing (innermost - zero cost when unconfigured)
            .Append<AITrackingSpeechToTextMiddleware>();              // Usage analytics + audit logging (via IAIOperationTracker)

        builder.AIImageGenerationMiddleware()
            .Append<AIOpenTelemetryImageGenerationMiddleware>()       // OpenTelemetry tracing (innermost - zero cost when unconfigured)
            .Append<AITrackingImageGenerationMiddleware>();           // Usage analytics + audit logging (via IAIOperationTracker)

        builder.AIDecisionMiddleware()
            .Append<AIOpenTelemetryDecisionMiddleware>()              // OpenTelemetry tracing (innermost - zero cost when unconfigured)
            .Append<AITrackingDecisionMiddleware>();                  // Usage analytics + audit logging (via IAIOperationTracker)

        builder.AIExtractionMiddleware()
            .Append<AIOpenTelemetryExtractionMiddleware>()            // OpenTelemetry tracing (innermost - zero cost when unconfigured)
            .Append<AITrackingExtractionMiddleware>();                // Usage analytics + audit logging (via IAIOperationTracker)

        // Tool infrastructure - auto-discover tools via [AITool] attribute
        builder.AITools()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IAITool, AIToolAttribute>(cache: true));

        // Content/media write tool authorization - every backend write tool (content-write/media-write
        // scopes) calls this before touching IContentEditingService/IContentPublishingService/
        // IMediaEditingService/IAIPropertyValueDispatcher, none of which self-authorize.
        services.AddSingleton<IUmbracoWriteAuthorizer, UmbracoWriteAuthorizer>();
        services.AddSingleton<IUmbracoReadAuthorizer, UmbracoReadAuthorizer>();

        // Property value operation infrastructure - dispatcher + handler discovery
        services.AddSingleton<IAIPropertyDefaultValueProvider, AIPropertyDefaultValueProvider>();
        services.AddSingleton<IAIPropertyValueDispatcher, AIPropertyValueDispatcher>();
        builder.AIPropertyValueHandlers()
            .Add(() => builder.TypeLoader.GetTypes<IAIPropertyValueHandler>());

        // Simplified value transformers - simplified LLM schema + expand-to-write transform, per editor
        builder.AISimplifiedPropertyValueTransformers()
            .Add(() => builder.TypeLoader.GetTypes<IAISimplifiedPropertyValueTransformer>());

        // Tool scope infrastructure - auto-discover scopes via [AIToolScope] attribute
        builder.AIToolScopes()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IAIToolScope, AIToolScopeAttribute>(cache: true));

        // Web fetch tool services
        services.AddSingleton<IUrlValidator, UrlValidator>();
        services.AddSingleton<IHtmlContentExtractor, HtmlContentExtractor>();
        services.AddSingleton<IWebContentFetcher, WebContentFetcher>();

        // HTTP client for web fetching
        services.AddHttpClient("WebFetchTool", (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<AIWebFetchOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            client.DefaultRequestHeaders.Add("User-Agent", "Umbraco.AI.WebFetchTool/1.0");
        })
        // Every connection is checked against private, local and reserved addresses, and redirects are
        // followed by WebContentFetcher so each hop is validated.
        .ConfigurePrimaryHttpMessageHandler(() => WebFetchConnector.CreatePrimaryHandler());

        // Configure web fetch options
        services.Configure<AIWebFetchOptions>(config.GetSection("Umbraco:AI:Tools:WebFetch"));

        // Background task queue for async audit recording
        services.AddSingleton<IBackgroundTaskQueue, BackgroundTaskQueue>();
        services.AddHostedService<BackgroundTaskQueueWorker>();

        // Function factory for creating MEAI AIFunction instances
        services.AddSingleton<IAIFunctionFactory, AIFunctionFactory>();

        // Editable model resolution
        services.AddSingleton<IAIEditableModelResolver, AIEditableModelResolver>();

        // Connection system
        services.AddSingleton<IAIConnectionRepository, InMemoryAIConnectionRepository>();
        services.AddSingleton<IAIConnectionService, AIConnectionService>();
        builder.AddNotificationAsyncHandler<AIConnectionDeletingNotification, AIConnectionDeletingNotificationHandler>();

        // Profile resolution
        services.AddSingleton<IAIProfileRepository, InMemoryAIProfileRepository>();
        services.AddSingleton<IAIProfileService, AIProfileService>();
        builder.AddNotificationAsyncHandler<AIProfileDeletingNotification, AIProfileDeletingNotificationHandler>();

        // Settings
        builder.AISettingsProviders();
        services.AddSingleton<IAISettingsRepository, InMemoryAISettingsRepository>();
        services.AddSingleton<IAISettingsService, AISettingsService>();
        builder.CacheRefreshers().Add<AISettingsCacheRefresher>();

        // Unified versioning service
        services.Configure<AIVersionCleanupPolicy>(config.GetSection("Umbraco:AI:VersionCleanupPolicy"));
        services.AddSingleton<IAIEntityVersionService, AIEntityVersionService>();
        services.AddRecurringBackgroundJob<AIVersionCleanupBackgroundJob>();

        // Versionable entity adapters for core entities
        builder.AIVersionableEntityAdapters()
            .Add<AIConnectionVersionableEntityAdapter>()
            .Add<AIProfileVersionableEntityAdapter>()
            .Add<AIContextVersionableEntityAdapter>()
            .Add<AIGuardrailVersionableEntityAdapter>()
            .Add<AITestVersionableEntityAdapter>();

        // Client factories
        services.AddSingleton<IAIChatClientFactory, AIChatClientFactory>();
        services.AddSingleton<IAIEmbeddingGeneratorFactory, AIEmbeddingGeneratorFactory>();
        services.AddSingleton<IAISpeechToTextClientFactory, AISpeechToTextClientFactory>();
        services.AddSingleton<IAIImageGeneratorFactory, AIImageGeneratorFactory>();
        services.AddSingleton<IAIDecisionClientFactory, AIDecisionClientFactory>();
        services.AddSingleton<IAIExtractionClientFactory, AIExtractionClientFactory>();

        // Capability-agnostic operation tracker (chat / embedding / speech-to-text / image), shared by
        // every tracking middleware and the image escape-hatch helper.
        services.AddSingleton<IAIOperationTracker, AIOperationTracker>();

        // What gets recorded for each tracked call. Internal, not an extension point: the tracker calls
        // these in registration order (see docs/plans/tracking-recorders). Audit first, so its entry and
        // its trace link exist before anything else records the call.
        services.AddSingleton<IAIOperationRecorder, AIAuditOperationRecorder>();
        services.AddSingleton<IAIOperationRecorder, AITraceOperationRecorder>();
        services.AddSingleton<IAIOperationRecorder, AIAnalyticsOperationRecorder>();
        services.AddSingleton<IAIOperationRecorder, AITestUsageOperationRecorder>();

        // High-level services
        services.AddSingleton<IAIChatService, AIChatService>();
        services.AddSingleton<IAIEmbeddingService, AIEmbeddingService>();
        services.AddSingleton<IAISpeechToTextService, AISpeechToTextService>();
        services.AddSingleton<IAIImageGenerationService, AIImageGenerationService>();
        services.AddSingleton<IAIDecisionService, AIDecisionService>();
        services.AddSingleton<IAIExtractionService, AIExtractionService>();

        // Media file text (read once, stored, cleaned up when the media item is deleted)
        services.AddSingleton<AIMediaTextService>();
        services.AddSingleton<IAIMediaTextService>(sp => sp.GetRequiredService<AIMediaTextService>());
        services.AddSingleton<IAIMediaTextCleanup>(sp => sp.GetRequiredService<AIMediaTextService>());
        builder.AddNotificationAsyncHandler<MediaDeletedNotification, AIMediaTextDeletedHandler>();
        // TODO: services.AddSingleton<IAIToolService, AIToolService>();

        // Context resource type infrastructure - auto-discover via [AIContextResourceType] attribute
        services.AddSingleton<IAIContextResourceTypeInfrastructure, AIContextResourceTypeInfrastructure>();
        builder.AIContextResourceTypes()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IAIContextResourceType, AIContextResourceTypeAttribute>(cache: true))
            // The Core-internal knowledge-content resource type has no [AIContextResourceType] attribute
            // (it is invisible to authors and the resource-type picker), so it is registered explicitly.
            .Add<KnowledgeContentResourceType>();

        // Knowledge sets - code-defined, package-embeddable knowledge, auto-discover via [AIKnowledgeSet] attribute
        builder.AIKnowledgeSets()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IAIKnowledgeSet, AIKnowledgeSetAttribute>(cache: true));

        // Context system
        services.AddSingleton<IAIContextRepository, InMemoryAIContextRepository>();
        services.AddSingleton<IAIContextService, AIContextService>();
        services.AddSingleton<IAIContextProcessor, AIContextProcessor>();
        services.AddSingleton<IAIContextAccessor, AIContextAccessor>();
        services.AddSingleton<IAIPersonalContextRepository, InMemoryAIPersonalContextRepository>();
        services.AddSingleton<IAIPersonalContextService, AIPersonalContextService>();
        builder.AddNotificationAsyncHandler<UserDeletedNotification, UserDeletedPersonalContextHandler>();
        builder.AddNotificationAsyncHandler<AIContextDeletedNotification, ContextDeletedPersonalContextHandler>();
        services.AddSingleton<IAIUserDataEraseService, AIUserDataEraseService>();
        builder.AddNotificationAsyncHandler<AIUserDataErasingNotification, UserDataErasingPersonalContextHandler>();

        // Context resolution - pluggable resolver system
        // Order: Profile -> Content -> KnowledgeSet -> Personal -> AdditionalResources. Later resolvers override
        // earlier ones. Content can override profile-level context; knowledge-set GUIDs are namespaced
        // so they never collide with user contexts (order only controls their prompt sequence, not
        // override); caller-owned ad-hoc resources take precedence and stay last (a no-op unless the
        // caller sets them).
        builder.AIContextResolvers()
            .Append<ProfileContextResolver>()
            .Append<ContentContextResolver>()
            .Append<KnowledgeSetContextResolver>()
            .Append<PersonalContextResolver>()
            .Append<AdditionalResourcesContextResolver>();
        services.AddSingleton<IAIContextResolutionService, AIContextResolutionService>();

        // Guardrail system
        services.AddSingleton<IAIGuardrailRepository, InMemoryAIGuardrailRepository>();
        services.AddSingleton<IAIGuardrailService, AIGuardrailService>();

        // Guardrail evaluator infrastructure - auto-discover via [AIGuardrailEvaluator] attribute
        services.AddSingleton<IAIGuardrailEvaluatorInfrastructure, AIGuardrailEvaluatorInfrastructure>();
        builder.AIGuardrailEvaluators()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IAIGuardrailEvaluator, AIGuardrailEvaluatorAttribute>(cache: true));

        // Guardrail resolution - pluggable resolver system.
        // Order: override first (only runs if set; source resolvers suppress themselves when override is set),
        // then source resolvers (profile/agent/prompt), then additional (always additive on top).
        builder.AIGuardrailResolvers()
            .Append<GuardrailIdsOverrideResolver>()
            .Append<ProfileGuardrailResolver>()
            .Append<AdditionalGuardrailIdsResolver>();
        services.AddSingleton<IAIGuardrailResolutionService, AIGuardrailResolutionService>();

        // Entity adapter infrastructure
        services.AddSingleton<IAIEntityContextHelper, AIEntityContextHelper>();

        // Entity adapter infrastructure - type-specific formatting + metadata + sub-types
        builder.AIEntityAdapters()
            .Add<GenericEntityAdapter>()    // Default adapter (EntityType = null)
            .Add<DocumentEntityAdapter>()   // CMS document adapter
            .Add<MediaEntityAdapter>()      // CMS media adapter
            .Add<MemberEntityAdapter>();    // CMS member adapter

        // Runtime context infrastructure
        // Single instance implements both accessor (for reading) and scope provider (for creating)
        services.AddSingleton<AIRuntimeContextScopeProvider>();
        services.AddSingleton<IAIRuntimeContextAccessor>(sp => sp.GetRequiredService<AIRuntimeContextScopeProvider>());
        services.AddSingleton<IAIRuntimeContextScopeProvider>(sp => sp.GetRequiredService<AIRuntimeContextScopeProvider>());

        // Runtime context contributors - executed in order
        builder.AIRuntimeContextContributors()
            .Append<UserContextContributor>()           // Ambient: adds current user info
            .Append<SerializedElementContributor>()    // Item-based: processes serialized elements (blocks) — runs before entity to claim unprefixed variables
            .Append<SerializedEntityContributor>()      // Item-based: processes serialized entities — prefixes variables when element present
            .Append<SectionContextContributor>()        // Item-based: extracts section pathname for context filtering
            .Append<SelectionContextContributor>()     // Item-based: extracts selection text as template variable
            .Append<DefaultSystemMessageContributor>(); // Fallback: handles remaining items

        // Register media image resolver
        builder.Services.AddSingleton<IAIUmbracoMediaResolver, AIUmbracoMediaResolver>();

        // AuditLog infrastructure
        // Note: IAIAuditLogRepository is registered by persistence layer
        services.AddSingleton<IAIAuditLogFactory, AIAuditLogFactory>();
        services.AddSingleton<IAIAuditLogService, AIAuditLogService>();

        // Background job for audit-log cleanup
        services.AddRecurringBackgroundJob<AIAuditLogCleanupBackgroundJob>();

        // Analytics infrastructure
        // Note: IAIUsageRecordRepository and IAIUsageStatisticsRepository are registered by persistence layer
        services.AddSingleton<IAIUsageRecordFactory, AIUsageRecordFactory>();
        services.AddSingleton<IAIUsageRecordingService, AIUsageRecordingService>();
        services.AddSingleton<IAIUsageAggregationService, AIUsageAggregationService>();
        services.AddSingleton<IAIUsageAnalyticsService, AIUsageAnalyticsService>();
        services.AddSingleton<IAIUsageStatisticsReader, AIUsageStatisticsReader>();
        services.AddSingleton<IAIUsageOverviewService, AIUsageOverviewService>();

        // Background jobs for analytics aggregation and cleanup
        services.AddRecurringBackgroundJob<AIUsageHourlyAggregationJob>();
        services.AddRecurringBackgroundJob<AIUsageDailyRollupJob>();
        services.AddRecurringBackgroundJob<AIUsageStatisticsCleanupJob>();

        // Auto-discover test features via [AITestFeature] attribute
        services.AddSingleton<IAITestFeatureInfrastructure, AITestFeatureInfrastructure>();
        builder.AITestFeatures()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IAITestFeature, AITestFeatureAttribute>(cache: true));

        // Auto-discover test graders via [AITestGrader] attribute
        services.AddSingleton<IAITestGraderInfrastructure, AITestGraderInfrastructure>();
        builder.AITestGraders()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IAITestGrader, AITestGraderAttribute>(cache: true));

        // Register test infrastructure services
        // Note: IAITestRepository and IAITestRunRepository are registered by persistence layer
        services.AddSingleton<AITestContextResolver>();
        services.AddSingleton<IAITestRunner, AITestRunner>();
        services.AddSingleton<IAITestService, AITestService>();
        services.AddSingleton<IAITestRunService, AITestRunService>();

        return builder;
    }
}
