using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace Umbraco.AI.Core.Settings;

/// <summary>
/// Service for managing AI settings.
/// </summary>
internal sealed class AISettingsService : IAISettingsService
{
    private readonly IAISettingsRepository _repository;
    private readonly IBackOfficeSecurityAccessor? _backOfficeSecurityAccessor;
    private readonly IAppPolicyCache _cache;
    private readonly IEventAggregator _eventAggregator;
    private readonly AISettingsProviderCollection _providers;
    private readonly DistributedCache _distributedCache;

    internal const string SettingsCacheKey = "Umbraco.AI.Settings";

    public AISettingsService(
        IAISettingsRepository repository,
        IAppPolicyCache cache,
        IEventAggregator eventAggregator,
        AISettingsProviderCollection providers,
        DistributedCache distributedCache,
        IBackOfficeSecurityAccessor? backOfficeSecurityAccessor = null)
    {
        _repository = repository;
        _cache = cache;
        _eventAggregator = eventAggregator;
        _providers = providers;
        _distributedCache = distributedCache;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    /// <inheritdoc />
    public async Task<AISettings> GetSettingsAsync(CancellationToken cancellationToken = default)
        => (await _cache.GetCacheItemAsync(
            SettingsCacheKey,
            async () => ApplyDefaults(await _repository.GetAsync(cancellationToken)),
            null))!;

    /// <inheritdoc />
    public async Task<T?> GetSettingValueAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (!_providers.GetDefinitions().TryGetValue(key, out var definition))
        {
            throw new KeyNotFoundException($"No setting is registered with the key '{key}'.");
        }

        var settings = await GetSettingsAsync(cancellationToken);
        var value = settings.AdditionalValues.TryGetValue(key, out var saved) ? saved : definition.DefaultValue;
        return value is T typed ? typed : default;
    }

    /// <inheritdoc />
    public async Task<AISettings> SaveSettingsAsync(
        AISettings settings,
        CancellationToken cancellationToken = default)
    {
        settings.AdditionalValues = NormalizeAdditionalValues(settings.AdditionalValues);

        var userId = _backOfficeSecurityAccessor?.BackOfficeSecurity?.CurrentUser?.Key;

        // Publish saving notification (before save)
        var messages = new EventMessages();
        var savingNotification = new AISettingsSavingNotification(settings, messages);
        await _eventAggregator.PublishAsync(savingNotification, cancellationToken);

        // Check if cancelled
        if (savingNotification.Cancel)
        {
            var errorMessages = string.Join("; ", messages.GetAll().Select(m => m.Message));
            throw new InvalidOperationException($"Settings save cancelled: {errorMessages}");
        }

        // Perform save
        var settingResult = ApplyDefaults(await _repository.SaveAsync(settings, userId, cancellationToken));

        // Clears the cached settings on every server (this one included), so the next read reloads them.
        _distributedCache.RefreshAll(AISettingsCacheRefresher.UniqueId);

        // Publish saved notification (after save)
        var savedNotification = new AISettingsSavedNotification(settingResult, messages)
            .WithStateFrom(savingNotification);
        await _eventAggregator.PublishAsync(savedNotification, cancellationToken);

        return settingResult;
    }

    // Reads return registered keys only, each with its default when nothing is saved.
    private AISettings ApplyDefaults(AISettings settings)
    {
        var values = new Dictionary<string, object?>();
        foreach (var definition in _providers.GetDefinitions().Values)
        {
            values[definition.Key] = settings.AdditionalValues.TryGetValue(definition.Key, out var saved)
                ? saved
                : definition.DefaultValue;
        }

        settings.AdditionalValues = values;
        return settings;
    }

    // Rejects unregistered keys and wrong types; returns the values converted to their definition's type.
    private Dictionary<string, object?> NormalizeAdditionalValues(IDictionary<string, object?> raw)
    {
        var definitions = _providers.GetDefinitions();
        var normalized = new Dictionary<string, object?>();

        foreach (var (key, rawValue) in raw)
        {
            if (!definitions.TryGetValue(key, out var definition))
            {
                throw new AISettingsValidationException($"'{key}' is not a registered setting.");
            }

            if (!definition.TryConvert(rawValue, out var value))
            {
                throw new AISettingsValidationException($"'{key}' must be a {definition.Type.Name}.");
            }

            normalized[key] = value;
        }

        return normalized;
    }
}
