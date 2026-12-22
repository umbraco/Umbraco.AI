using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Core.Settings;

/// <summary>
/// Clears the cached AI settings on every server in a load-balanced setup after a save.
/// </summary>
internal sealed class AISettingsCacheRefresher : CacheRefresherBase<AISettingsCacheRefresherNotification>
{
    private readonly ILogger<AISettingsCacheRefresher> _logger;

    /// <summary>
    /// The unique identifier of this cache refresher.
    /// </summary>
    public static readonly Guid UniqueId = Guid.Parse("6f0b1d6a-3a52-4d0e-9a41-7c2f5e8b9d14");

    public AISettingsCacheRefresher(
        AppCaches appCaches,
        IEventAggregator eventAggregator,
        ICacheRefresherNotificationFactory factory,
        ILogger<AISettingsCacheRefresher> logger)
        : base(appCaches, eventAggregator, factory)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public override Guid RefresherUniqueId => UniqueId;

    /// <inheritdoc />
    public override string Name => "Umbraco AI Settings Cache Refresher";

    /// <inheritdoc />
    public override void RefreshAll()
    {
        AppCaches.RuntimeCache.Clear(AISettingsService.SettingsCacheKey);
        _logger.LogInformation("AI settings cache cleared");
        base.RefreshAll();
    }

    /// <inheritdoc />
    public override void Refresh(int id) => RefreshAll();

    /// <inheritdoc />
    public override void Refresh(Guid id) => RefreshAll();

    /// <inheritdoc />
    public override void Remove(int id) => RefreshAll();
}
