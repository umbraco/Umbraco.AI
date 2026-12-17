using Anthropic;
using Anthropic.Core;
using Anthropic.Models.Models;
using Microsoft.Extensions.Caching.Memory;
using Umbraco.AI.Anthropic.Errors;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Core.Providers.Errors;

namespace Umbraco.AI.Anthropic;

/// <summary>
/// AI provider for Anthropic services.
/// </summary>
[AIProvider("anthropic", "Anthropic")]
public class AnthropicProvider : AIProviderBase<AnthropicProviderSettings>
{
    private const string CacheKeyPrefix = "Anthropic_Models_";
    private const string ModelCapabilityCacheKeyPrefix = "Anthropic_ModelCapability_";

    /// <summary>
    /// The API's maximum page size for the models endpoint. Without it the endpoint pages at 20, which
    /// silently truncates the model list.
    /// </summary>
    private const int ModelPageSize = 1000;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    private readonly IMemoryCache _cache;

    /// <summary>
    /// Initializes a new instance of the <see cref="AnthropicProvider"/> class.
    /// </summary>
    /// <param name="infrastructure">The provider infrastructure.</param>
    /// <param name="cache">The memory cache.</param>
    public AnthropicProvider(IAIProviderInfrastructure infrastructure, IMemoryCache cache)
        : base(infrastructure)
    {
        _cache = cache;
        
        WithCapability<AnthropicChatCapability>();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Handles Anthropic's mid-stream SSE error envelope (e.g. <c>overloaded_error</c>, issue #174)
    /// and the SDK's HTTP-status exceptions, falling back to the shared transport mapping for
    /// anything else.
    /// </remarks>
    public override AIProviderErrorInfo ClassifyError(Exception exception)
        => AnthropicErrorMapping.TryClassify(exception) ?? base.ClassifyError(exception);

    /// <summary>
    /// Gets all available models from the Anthropic API with caching, including the per-model capability
    /// facts the API reports.
    /// </summary>
    /// <param name="settings">The provider settings containing API credentials.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <remarks>
    /// The models endpoint reports a <c>capabilities</c> object per model, so which settings a model
    /// accepts is available as data rather than inferred from its ID. Each model's facts are additionally
    /// cached under their own key so the per-request path can read them without any I/O — see
    /// <see cref="TryGetModelCapability"/>.
    /// </remarks>
    internal async Task<IReadOnlyList<AnthropicModelCapability>> GetAvailableModelsAsync(
        AnthropicProviderSettings settings,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            throw new InvalidOperationException("Anthropic API key is required.");
        }

        var cacheKey = GetCacheKey(settings);

        if (_cache.TryGetValue<IReadOnlyList<AnthropicModelCapability>>(cacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        var client = CreateSdkClient(settings);
        var models = new List<AnthropicModelCapability>();

        var page = await client.Models.List(new ModelListParams { Limit = ModelPageSize }, cancellationToken);
        while (true)
        {
            foreach (var model in page.Items)
            {
                models.Add(new AnthropicModelCapability(model.ID, ReadEffortSupport(model), ReadMaxTokens(model), ReadPdfInputSupport(model)));
            }

            if (!page.HasNext())
            {
                break;
            }

            page = await page.Next(cancellationToken);
        }

        _cache.Set(cacheKey, (IReadOnlyList<AnthropicModelCapability>)models, CacheDuration);

        // Capability facts belong to the model, not to the connection, so they are cached per model ID as
        // well. This is what lets the per-request path consult them synchronously.
        foreach (var model in models)
        {
            _cache.Set(ModelCapabilityCacheKeyPrefix + model.Id, model, CacheDuration);
        }

        return models;
    }

    /// <summary>
    /// Reads a model's cached capability facts, or <c>null</c> when the model has not been fetched.
    /// </summary>
    /// <param name="modelId">The model ID.</param>
    /// <remarks>
    /// Warm by construction on the request path: a chat client cannot exist without the capability having
    /// fetched the model list first. Returns null for a model absent from that list, where the caller
    /// falls back to inferring support from the ID.
    /// </remarks>
    internal AnthropicModelCapability? TryGetModelCapability(string? modelId)
        => string.IsNullOrWhiteSpace(modelId)
            ? null
            : _cache.TryGetValue<AnthropicModelCapability>(ModelCapabilityCacheKeyPrefix + modelId, out var cached)
                ? cached
                : null;

    /// <summary>
    /// Reads whether the API reported effort support for a model, treating an absent capabilities object
    /// as "not reported" rather than as unsupported.
    /// </summary>
    private static bool? ReadEffortSupport(ModelInfo model)
    {
        try
        {
            return model.Capabilities?.Effort?.Supported;
        }
        catch (Exception)
        {
            // Older API versions and non-first-party gateways may omit the capabilities object entirely.
            return null;
        }
    }

    /// <summary>
    /// Reads whether the API reported PDF input support for a model, treating an absent capabilities object
    /// as "not reported" rather than as unsupported.
    /// </summary>
    private static bool? ReadPdfInputSupport(ModelInfo model)
    {
        try
        {
            return model.Capabilities?.PdfInput?.Supported;
        }
        catch (Exception)
        {
            // Older API versions and non-first-party gateways may omit the capabilities object entirely.
            return null;
        }
    }

    /// <summary>
    /// Reads the highest <c>max_tokens</c> value the API reported for a model, treating an absent or
    /// non-positive value as "not reported".
    /// </summary>
    private static long? ReadMaxTokens(ModelInfo model)
    {
        try
        {
            return model.MaxTokens > 0 ? model.MaxTokens : null;
        }
        catch (Exception)
        {
            // Non-first-party gateways may omit the field.
            return null;
        }
    }

    /// <summary>
    /// Creates the Anthropic SDK client, for both the models call and chat. Overridable so a test can
    /// serve canned responses without reaching the API; production behaviour is
    /// <see cref="CreateAnthropicClient"/>.
    /// </summary>
    /// <param name="settings">The provider settings containing API credentials.</param>
    internal virtual AnthropicClient CreateSdkClient(AnthropicProviderSettings settings)
        => CreateAnthropicClient(settings);

    /// <summary>
    /// Creates an Anthropic client configured with the provided settings.
    /// </summary>
    internal static AnthropicClient CreateAnthropicClient(AnthropicProviderSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            throw new InvalidOperationException("Anthropic API key is required.");
        }

        // SDK 13 sends ApiKey as "Authorization: Bearer" instead of "X-Api-Key". Anthropic's API accepts
        // either, but the Endpoint setting commonly points at a gateway or proxy written for X-Api-Key (and
        // defaults to the public API), so the key keeps going out in that header, as it did before. Both
        // credentials are nulled so nothing is picked up from the environment alongside it.
        var options = new ClientOptions
        {
            ApiKey = null,
            AuthToken = null,
            ExtraHeaders = new Dictionary<string, string> { ["X-Api-Key"] = settings.ApiKey },
        };

        if (!string.IsNullOrWhiteSpace(settings.Endpoint))
        {
            options.BaseUrl = settings.Endpoint;
        }

        return new AnthropicClient(options);
    }

    private static string GetCacheKey(AnthropicProviderSettings settings)
    {
        // Cache per API key + endpoint combination
        var endpoint = settings.Endpoint ?? "default";
        return $"{CacheKeyPrefix}{settings.ApiKey?.GetHashCode()}:{endpoint}";
    }
}