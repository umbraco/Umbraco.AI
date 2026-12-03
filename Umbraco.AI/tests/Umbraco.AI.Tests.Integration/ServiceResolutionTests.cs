using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Connections;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Embeddings;
using Umbraco.AI.Core.Extraction;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Core.SpeechToText;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.AI.Core.Versioning;
using Umbraco.AI.Tests.Common.Fakes;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Sync;

#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability's DI wiring
#pragma warning disable UMBRACOAI_EXTRACTION // Exercises the experimental extraction capability's DI wiring

namespace Umbraco.AI.Tests.Integration;

/// <summary>
/// Targeted DI tests that verify our custom registration logic works correctly.
/// These are NOT tests that "DI works" - they test that our specific registrations
/// and provider discovery mechanism are correctly implemented.
/// </summary>
/// <remarks>
/// These tests use direct service registration (bypassing Umbraco's collection builder)
/// to verify that the core service graph can be resolved correctly.
/// </remarks>
public class ServiceResolutionTests : IDisposable
{
    private readonly ServiceProvider _serviceProvider;

    public ServiceResolutionTests()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Umbraco:AI:DefaultChatProfileAlias"] = "default-chat",
                ["Umbraco:AI:DefaultEmbeddingProfileAlias"] = "default-embedding"
            })
            .Build();

        // Register AI services directly (simulating what AddUmbracoAICore does)
        RegisterAIServices(services, configuration);

        _serviceProvider = services.BuildServiceProvider();
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
    }

    #region Smoke Test - Critical Service Graph

    [Fact]
    public void IAIChatService_CanBeResolved_WithEntireDependencyChain()
    {
        // This smoke test verifies the entire critical service graph resolves.
        // If any registration is missing, this will fail.
        var chatService = _serviceProvider.GetService<IAIChatService>();

        chatService.ShouldNotBeNull();
    }

    [Fact]
    public void AIProviderCollection_CanBeResolved()
    {
        var providers = _serviceProvider.GetService<AIProviderCollection>();

        providers.ShouldNotBeNull();
    }

    [Fact]
    public void IAIChatClientFactory_CanBeResolved()
    {
        var factory = _serviceProvider.GetService<IAIChatClientFactory>();

        factory.ShouldNotBeNull();
    }

    [Fact]
    public void IAISpeechToTextService_CanBeResolved()
    {
        var service = _serviceProvider.GetService<IAISpeechToTextService>();

        service.ShouldNotBeNull();
    }

    /// <summary>
    /// DC-3 (AC3)'s DI-wiring smoke check — <see cref="IAIDecisionService"/> and its full dependency
    /// chain (<see cref="IAIDecisionClientFactory"/>, the decision middleware collection, runtime
    /// context infrastructure) resolve exactly as the real <c>AddUmbracoAICore</c> composer root wires
    /// them (mirrored below in <see cref="RegisterAIServices"/>), with no missing registration.
    /// Resolution succeeds regardless of <c>Umbraco:AI:Experimental:Decision</c> — like every other
    /// experimental capability, the flag gates capability *visibility*
    /// (<see cref="Umbraco.AI.Core.Settings.IAIExperimentalFeatures"/>, exercised by
    /// <c>AIExperimentalFeaturesTests</c>), not DI registration itself.
    /// </summary>
    [Fact]
    public void IAIDecisionService_CanBeResolved()
    {
        var service = _serviceProvider.GetService<IAIDecisionService>();

        service.ShouldNotBeNull();
    }

    [Fact]
    public void IAIDecisionClientFactory_CanBeResolved()
    {
        var factory = _serviceProvider.GetService<IAIDecisionClientFactory>();

        factory.ShouldNotBeNull();
    }

    [Fact]
    public void IAIExtractionService_CanBeResolved()
    {
        var service = _serviceProvider.GetService<IAIExtractionService>();

        service.ShouldNotBeNull();
    }

    [Fact]
    public void IAIExtractionClientFactory_CanBeResolved()
    {
        var factory = _serviceProvider.GetService<IAIExtractionClientFactory>();

        factory.ShouldNotBeNull();
    }

    [Fact]
    public void IAISpeechToTextClientFactory_CanBeResolved()
    {
        var factory = _serviceProvider.GetService<IAISpeechToTextClientFactory>();

        factory.ShouldNotBeNull();
    }

    [Fact]
    public void IAIProfileService_CanBeResolved()
    {
        var service = _serviceProvider.GetService<IAIProfileService>();

        service.ShouldNotBeNull();
    }

    [Fact]
    public void IAIConnectionService_CanBeResolved()
    {
        var service = _serviceProvider.GetService<IAIConnectionService>();

        service.ShouldNotBeNull();
    }

    [Fact]
    public void IAIEditableModelResolver_CanBeResolved()
    {
        var resolver = _serviceProvider.GetService<IAIEditableModelResolver>();

        resolver.ShouldNotBeNull();
    }

    #endregion

    #region Infrastructure Services

    [Fact]
    public void IAIProviderInfrastructure_CanBeResolved()
    {
        var infrastructure = _serviceProvider.GetService<IAIProviderInfrastructure>();

        infrastructure.ShouldNotBeNull();
    }

    [Fact]
    public void IAICapabilityFactory_CanBeResolved()
    {
        var factory = _serviceProvider.GetService<IAICapabilityFactory>();

        factory.ShouldNotBeNull();
    }

    [Fact]
    public void IAIEditableModelSchemaBuilder_CanBeResolved()
    {
        var builder = _serviceProvider.GetService<IAIEditableModelSchemaBuilder>();

        builder.ShouldNotBeNull();
    }

    #endregion

    #region Repository Services

    [Fact]
    public void IAIConnectionRepository_CanBeResolved()
    {
        var repository = _serviceProvider.GetService<IAIConnectionRepository>();

        repository.ShouldNotBeNull();
    }

    [Fact]
    public void IAIProfileRepository_CanBeResolved()
    {
        var repository = _serviceProvider.GetService<IAIProfileRepository>();

        repository.ShouldNotBeNull();
    }

    #endregion

    #region Provider Collection Contains Fake Provider

    [Fact]
    public void AIProviderCollection_ContainsRegisteredProvider()
    {
        var providers = _serviceProvider.GetRequiredService<AIProviderCollection>();

        var provider = providers.GetById("fake-provider");

        provider.ShouldNotBeNull();
        provider!.Id.ShouldBe("fake-provider");
        provider.Name.ShouldBe("Fake Provider");
    }

    [Fact]
    public void AIProviderCollection_CanGetChatCapabilityFromProvider()
    {
        var providers = _serviceProvider.GetRequiredService<AIProviderCollection>();

        var capability = providers.GetCapability<IAIChatCapability>("fake-provider");

        capability.ShouldNotBeNull();
    }

    [Fact]
    public void AIProviderCollection_CanGetSpeechToTextCapabilityFromProvider()
    {
        var providers = _serviceProvider.GetRequiredService<AIProviderCollection>();

        var capability = providers.GetCapability<IAISpeechToTextCapability>("fake-provider");

        capability.ShouldNotBeNull();
    }

    #endregion

    /// <summary>
    /// Registers AI services directly, simulating what AddUmbracoAICore does but bypassing
    /// Umbraco's collection builder pattern (which requires TypeLoader that can't be mocked).
    /// </summary>
    private static void RegisterAIServices(IServiceCollection services, IConfiguration configuration)
    {
        // Register configuration (required by AIEditableModelResolver)
        services.AddSingleton<IConfiguration>(configuration);

        // Bind AIOptions
        services.Configure<AIOptions>(configuration.GetSection("Umbraco:AI"));

        // Experimental feature gate
        services.Configure<Umbraco.AI.Core.Settings.AIExperimentalOptions>(configuration.GetSection("Umbraco:AI:Experimental"));
        services.AddSingleton<Umbraco.AI.Core.Settings.IAIExperimentalFeatures, Umbraco.AI.Core.Settings.AIExperimentalFeatures>();

        // Provider infrastructure
        services.AddSingleton<IAICapabilityFactory, AICapabilityFactory>();
        services.AddSingleton<IAIEditableModelSchemaBuilder, AIEditableModelSchemaBuilder>();
        services.AddSingleton<IAIProviderInfrastructure, AIProviderInfrastructure>();

        // Register a fake provider (in real scenario, these are auto-discovered)
        var fakeProvider = new FakeAIProvider("fake-provider", "Fake Provider")
            .WithChatCapability()
            .WithEmbeddingCapability()
            .WithSpeechToTextCapability();
        services.AddSingleton<IAIProvider>(fakeProvider);

        // Create provider collection from registered providers
        services.AddSingleton<AIProviderCollection>(sp =>
        {
            var providers = sp.GetServices<IAIProvider>();
            return new AIProviderCollection(() => providers);
        });

        // Middleware collections (empty for tests)
        services.AddSingleton<AIChatMiddlewareCollection>(
            _ => new AIChatMiddlewareCollection(() => Enumerable.Empty<IAIChatMiddleware>()));
        services.AddSingleton<AIEmbeddingMiddlewareCollection>(
            _ => new AIEmbeddingMiddlewareCollection(() => Enumerable.Empty<IAIEmbeddingMiddleware>()));
        services.AddSingleton<AISpeechToTextMiddlewareCollection>(
            _ => new AISpeechToTextMiddlewareCollection(() => Enumerable.Empty<IAISpeechToTextMiddleware>()));
#pragma warning disable UMBRACOAI_IMAGEGEN
        services.AddSingleton<Umbraco.AI.Core.ImageGeneration.AIImageGenerationMiddlewareCollection>(
            _ => new Umbraco.AI.Core.ImageGeneration.AIImageGenerationMiddlewareCollection(() => Enumerable.Empty<Umbraco.AI.Core.ImageGeneration.IAIImageGenerationMiddleware>()));
#pragma warning restore UMBRACOAI_IMAGEGEN
        services.AddSingleton<AIDecisionMiddlewareCollection>(
            _ => new AIDecisionMiddlewareCollection(() => Enumerable.Empty<IAIDecisionMiddleware>()));
        services.AddSingleton<AIExtractionMiddlewareCollection>(
            _ => new AIExtractionMiddlewareCollection(() => Enumerable.Empty<IAIExtractionMiddleware>()));

        // Runtime context infrastructure
        services.AddHttpContextAccessor();
        services.AddSingleton<AIRuntimeContextScopeProvider>();
        services.AddSingleton<IAIRuntimeContextAccessor>(sp => sp.GetRequiredService<AIRuntimeContextScopeProvider>());
        services.AddSingleton<IAIRuntimeContextScopeProvider>(sp => sp.GetRequiredService<AIRuntimeContextScopeProvider>());

        // Runtime context contributors collection (empty for tests)
        services.AddSingleton<AIRuntimeContextContributorCollection>(
            _ => new AIRuntimeContextContributorCollection(() => Enumerable.Empty<IAIRuntimeContextContributor>()));

        // Settings resolution
        services.AddSingleton<IAIEditableModelResolver, AIEditableModelResolver>();

        // Settings service (required by AIProfileService)
        services.AddSingleton<IAppPolicyCache>(NoAppCache.Instance);
        services.AddSingleton<IAISettingsRepository, InMemoryAISettingsRepository>();
        services.AddSingleton<IAISettingsService, AISettingsService>();
        services.AddSingleton(new AISettingsProviderCollection(() => []));
        services.AddSingleton(new DistributedCache(new Mock<IServerMessenger>().Object, new CacheRefresherCollection(() => [])));

        // Event aggregator (required by services that publish notifications)
        services.AddSingleton(new Mock<IEventAggregator>().Object);

        // Unified versioning service (stub implementation for tests)
        services.AddSingleton<AIVersionableEntityAdapterCollection>(_ =>
            new AIVersionableEntityAdapterCollection(() => Enumerable.Empty<IAIVersionableEntityAdapter>()));
        services.AddSingleton<IAIEntityVersionRepository, InMemoryAIEntityVersionRepository>();
        services.AddSingleton<IAIEntityVersionService, AIEntityVersionService>();

        // Connection system
        services.AddSingleton<IAIConnectionRepository, InMemoryAIConnectionRepository>();
        services.AddSingleton<IAIConnectionService, AIConnectionService>();

        // Profile resolution
        services.AddSingleton<IAIProfileRepository, InMemoryAIProfileRepository>();
        services.AddSingleton<IAIProfileService, AIProfileService>();

        // Guardrail system
        services.AddSingleton<IAIGuardrailRepository, InMemoryAIGuardrailRepository>();
        services.AddSingleton<IAIGuardrailService, AIGuardrailService>();

        // Context system
        services.AddSingleton<IAIContextRepository, InMemoryAIContextRepository>();
        services.AddSingleton<IAIContextService, AIContextService>();

        // Client factories
        services.AddSingleton<IAIChatClientFactory, AIChatClientFactory>();
        services.AddSingleton<IAIEmbeddingGeneratorFactory, AIEmbeddingGeneratorFactory>();
        services.AddSingleton<IAISpeechToTextClientFactory, AISpeechToTextClientFactory>();
#pragma warning disable UMBRACOAI_IMAGEGEN
        services.AddSingleton<Umbraco.AI.Core.ImageGeneration.IAIImageGeneratorFactory, Umbraco.AI.Core.ImageGeneration.AIImageGeneratorFactory>();
#pragma warning restore UMBRACOAI_IMAGEGEN
        services.AddSingleton<IAIDecisionClientFactory, AIDecisionClientFactory>();
        services.AddSingleton<IAIExtractionClientFactory, AIExtractionClientFactory>();

        // Tool system (empty collection / no scopes for the integration DI smoke test)
        services.AddSingleton(new AIToolScopeCollection(() => []));
        services.AddSingleton(new AIToolCollection(() => []));
        services.AddSingleton<IAIFunctionFactory, Umbraco.AI.Core.Tools.AIFunctionFactory>();

        // High-level services
        services.AddSingleton<IAIChatService, AIChatService>();
        services.AddSingleton<IAISpeechToTextService, AISpeechToTextService>();
#pragma warning disable UMBRACOAI_IMAGEGEN
        services.AddSingleton<Umbraco.AI.Core.ImageGeneration.IAIImageGenerationService, Umbraco.AI.Core.ImageGeneration.AIImageGenerationService>();
#pragma warning restore UMBRACOAI_IMAGEGEN
        services.AddSingleton<IAIDecisionService, AIDecisionService>();
        services.AddSingleton<IAIExtractionService, AIExtractionService>();

        // Required for options
        services.AddLogging();
        services.AddOptions();
    }
}
