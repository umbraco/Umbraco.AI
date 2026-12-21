// MEM-01 AC11 - a second server reads the new add-on setting value after a save on the first
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using Shouldly;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Sync;
using Umbraco.Cms.Infrastructure.Sync;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Extensions;

namespace Umbraco.AI.Tests.Integration.Cms;

/// <summary>
/// Runs the real <see cref="AISettingsService"/>, <see cref="DistributedCache"/> and
/// <see cref="AISettingsCacheRefresher"/> on the CMS integration host with caching and cache refreshers
/// switched back on (the harness turns both off by default). The "second server" is another service over
/// the same repository with its own cache, reached only through the messenger's remote delivery.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.None)]
internal sealed class AISettingsCacheRefresherTests : UmbracoIntegrationTest
{
    private const string FlagKey = "Test.Flag";

    private AppCaches _secondServerCaches = null!;

    internal sealed class FlagProvider : IAISettingsProvider
    {
        public IEnumerable<AISettingDefinition> GetDefinitions()
            => [new AISettingDefinition(FlagKey, typeof(bool), true)];
    }

    // Hands out a fresh copy per read, like a database does, so a cached instance can only go stale through the cache.
    internal sealed class CopyingRepository : IAISettingsRepository
    {
        private Dictionary<string, object?> _values = [];

        public Task<AISettings> GetAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new AISettings { AdditionalValues = new Dictionary<string, object?>(_values) });

        public Task<AISettings> SaveAsync(AISettings settings, Guid? userId = null, CancellationToken cancellationToken = default)
        {
            _values = new Dictionary<string, object?>(settings.AdditionalValues);
            return GetAsync(cancellationToken);
        }
    }

    // Runs refreshers on this server and "delivers" them to the second server, as a load-balanced messenger would.
    private sealed class TwoServerMessenger(IJsonSerializer serializer, Func<ICacheRefresher> secondServerRefresher)
        : ServerMessengerBase(distributedEnabled: true, serializer)
    {
        public override void SendMessages() { }

        public override void Sync() { }

        protected override void DeliverRemote(
            ICacheRefresher refresher, MessageType messageType, IEnumerable<object>? ids = null, string? json = null)
            => DeliverLocalTo(secondServerRefresher(), messageType);

        private void DeliverLocalTo(ICacheRefresher refresher, MessageType messageType)
        {
            if (messageType == MessageType.RefreshAll)
            {
                refresher.RefreshAll();
            }
        }
    }

    protected override void CustomTestSetup(IUmbracoBuilder builder)
    {
        _secondServerCaches = new AppCaches(
            new DeepCloneAppCache(new ObjectCacheAppCache()),
            NoAppCache.Instance,
            new IsolatedCaches(_ => new DeepCloneAppCache(new ObjectCacheAppCache())));

        builder.Services.AddUnique(_ => new AppCaches(
            new DeepCloneAppCache(new ObjectCacheAppCache()),
            NoAppCache.Instance,
            new IsolatedCaches(_ => new DeepCloneAppCache(new ObjectCacheAppCache()))));

        builder.Services.AddUnique<IServerMessenger>(sp => new TwoServerMessenger(
            sp.GetRequiredService<IJsonSerializer>(),
            () => new AISettingsCacheRefresher(
                _secondServerCaches,
                Mock.Of<IEventAggregator>(),
                Mock.Of<ICacheRefresherNotificationFactory>(),
                NullLogger<AISettingsCacheRefresher>.Instance)));

        builder.Services.AddSingleton<IAISettingsRepository, CopyingRepository>();
        builder.AISettingsProviders().Add<FlagProvider>();
        builder.CacheRefreshers().Add<AISettingsCacheRefresher>();
        builder.Services.AddSingleton<AISettingsService>();
    }

    [Test]
    public async Task SecondServer_ReadsTheNewValueAfterASaveOnTheFirst()
    {
        var first = GetRequiredService<AISettingsService>();
        var second = new AISettingsService(
            GetRequiredService<IAISettingsRepository>(),
            _secondServerCaches.RuntimeCache,
            Mock.Of<IEventAggregator>(),
            GetRequiredService<AISettingsProviderCollection>(),
            GetRequiredService<DistributedCache>());

        // Fill both caches with the default first, so a stale read is possible.
        (await first.GetSettingValueAsync<bool>(FlagKey)).ShouldBeTrue();
        (await second.GetSettingValueAsync<bool>(FlagKey)).ShouldBeTrue();

        await first.SaveSettingsAsync(new AISettings
        {
            AdditionalValues = new Dictionary<string, object?> { [FlagKey] = false },
        });

        (await first.GetSettingValueAsync<bool>(FlagKey)).ShouldBeFalse();
        (await second.GetSettingValueAsync<bool>(FlagKey)).ShouldBeFalse();
    }
}
