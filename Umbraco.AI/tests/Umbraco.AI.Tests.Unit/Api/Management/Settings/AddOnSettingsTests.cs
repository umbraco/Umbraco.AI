// MEM-01 — Add-on settings on the AI Settings screen (AC1-AC4, AC7-AC12)
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Persistence.Settings;
using Umbraco.AI.Tests.Common.Builders;
using Umbraco.AI.Web.Api.Management.Settings.Controllers;
using Umbraco.AI.Web.Api.Management.Settings.Mapping;
using Umbraco.AI.Web.Api.Management.Settings.Models;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;

namespace Umbraco.AI.Tests.Unit.Api.Management.Settings;

// Real entry point: GetSettingsController / UpdateSettingsController + SettingsMapDefinition (as in
// DefaultDecisionProfileSettingsTests), over the real AISettingsService with a provider registering
// Test.Flag (bool, default true) and a repository backed by the real AISettingsFactory over raw rows.
//
// AC11 is a cache-refresher check: no CMS integration harness exists in the unit project, so it stays
// pending until the refresher is built (it needs UmbracoIntegrationTest with caching switched on).
public class AddOnSettingsTests
{
    private sealed class FlagProvider : IAISettingsProvider
    {
        public IEnumerable<AISettingDefinition> GetDefinitions()
            => [new AISettingDefinition("Test.Flag", typeof(bool), true)];
    }

    // Stores raw rows and maps them with the real factory, as the EF Core repository does.
    private sealed class RowBackedRepository(AISettingsProviderCollection providers) : IAISettingsRepository
    {
        public List<AISettingsEntity> Rows { get; } = [];

        public Task<AISettings> GetAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(AISettingsFactory.BuildDomain(Rows, providers.GetDefinitions()));

        public Task<AISettings> SaveAsync(AISettings settings, Guid? userId = null, CancellationToken cancellationToken = default)
        {
            var built = AISettingsFactory.BuildEntities(settings, Rows, userId, providers.GetDefinitions()).ToList();
            Rows.AddRange(built.Where(e => !Rows.Contains(e)));
            return GetAsync(cancellationToken);
        }
    }

    private sealed class OlderSettingsService : IAISettingsService
    {
        public Task<AISettings> GetSettingsAsync(CancellationToken cancellationToken = default) => Task.FromResult(new AISettings());
        public Task<AISettings> SaveSettingsAsync(AISettings settings, CancellationToken cancellationToken = default) => Task.FromResult(settings);
    }

    private sealed class Harness
    {
        public Harness(bool registerFlag = true)
        {
            var providers = new AISettingsProviderCollection(() => registerFlag ? [new FlagProvider()] : []);
            Repository = new RowBackedRepository(providers);
            Service = new AISettingsService(Repository, NoAppCache.Instance, Mock.Of<IEventAggregator>(), providers);
            Mapper = new UmbracoMapper(
                new MapDefinitionCollection(() => new IMapDefinition[] { new SettingsMapDefinition() }),
                Mock.Of<ICoreScopeProvider>(),
                NullLogger<UmbracoMapper>.Instance);
            ProfileService = new Mock<IAIProfileService>();
        }

        public RowBackedRepository Repository { get; }
        public AISettingsService Service { get; }
        public UmbracoMapper Mapper { get; }
        public Mock<IAIProfileService> ProfileService { get; }

        public SettingsResponseModel Get()
            => (SettingsResponseModel)((OkObjectResult)new GetSettingsController(Service, Mapper).GetSettings().GetAwaiter().GetResult()).Value!;

        public IActionResult Put(UpdateSettingsRequestModel request)
            => new UpdateSettingsController(Service, ProfileService.Object, Mapper).UpdateSettings(request).GetAwaiter().GetResult();
    }

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    #region Happy path

    public class GivenARegisteredSettingWithNothingSaved
    {
        private readonly Harness _h = new();

        // AC1
        [Fact]
        public void GetSettings_ReturnsTheDefault() => _h.Get().Additional["Test.Flag"].ShouldBe(true);
    }

    public class GivenARegisteredSettingSavedAsFalse
    {
        private readonly Harness _h = new();

        public GivenARegisteredSettingSavedAsFalse()
        {
            _h.Put(new UpdateSettingsRequestModel
            {
                Additional = new Dictionary<string, object?> { ["Test.Flag"] = Json("false") },
            }).ShouldBeAssignableTo<OkObjectResult>();
        }

        // AC2
        [Fact]
        public void GetSettings_ReturnsTheSavedValue() => _h.Get().Additional["Test.Flag"].ShouldBe(false);

        // AC3
        [Fact]
        public async Task GetSettingValueAsync_ReturnsTheSavedValue()
            => (await _h.Service.GetSettingValueAsync<bool>("Test.Flag")).ShouldBeFalse();
    }

    public class GivenAddOnSettingsAreRegistered
    {
        private readonly Harness _h = new();
        private readonly Guid _newProfileId = Guid.NewGuid();

        public GivenAddOnSettingsAreRegistered()
        {
            _h.ProfileService
                .Setup(x => x.GetProfileAsync(_newProfileId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIProfileBuilder().WithId(_newProfileId).WithCapability(AICapability.Chat).Build());

            _h.Put(new UpdateSettingsRequestModel { DefaultChatProfileId = _newProfileId })
                .ShouldBeAssignableTo<OkObjectResult>();
        }

        // AC4
        [Fact]
        public void GetSettings_ReturnsTheNewDefaultChatProfile() => _h.Get().DefaultChatProfileId.ShouldBe(_newProfileId);
    }

    public class GivenAStoredRowNoPackageRegisters
    {
        private readonly Harness _h = new();

        public GivenAStoredRowNoPackageRegisters()
        {
            _h.Repository.Rows.Add(new AISettingsEntity { Id = Guid.NewGuid(), Key = "Old.Addon.Flag", Value = "true" });
        }

        // AC9
        [Fact]
        public void GetSettings_LeavesTheRowOut() => _h.Get().Additional.ShouldNotContainKey("Old.Addon.Flag");

        // AC10
        [Fact]
        public void UpdateSettings_LeavesTheRowUnchanged()
        {
            _h.Put(new UpdateSettingsRequestModel
            {
                Additional = new Dictionary<string, object?> { ["Test.Flag"] = Json("false") },
            }).ShouldBeAssignableTo<OkObjectResult>();

            _h.Repository.Rows.Single(r => r.Key == "Old.Addon.Flag").Value.ShouldBe("true");
        }
    }

    public class GivenTwoServersSharingOneDatabase
    {
        public GivenTwoServersSharingOneDatabase()
        {
            // Two AISettingsService instances over one repository, each with settings cached; Test.Flag read on both.
        }

        // AC11
        [Fact(Skip = "Pending")]
        public void SecondServer_ReadsTheNewValueAfterASaveOnTheFirst()
        {
            // When: PUT Test.Flag = false on the first server, and the cache refresher runs for the second
            // Then: (await secondServer.GetSettingValueAsync<bool>("Test.Flag")).ShouldBeFalse();
        }
    }

    public class GivenAnOlderIAISettingsServiceImplementation
    {
        // AC12
        [Fact]
        public async Task GetSettingValueAsync_ThrowsNotSupported()
        {
            IAISettingsService older = new OlderSettingsService();

            await Should.ThrowAsync<NotSupportedException>(() => older.GetSettingValueAsync<bool>("Test.Flag"));
        }
    }

    #endregion

    #region Sad path

    public class GivenAnUnregisteredKey
    {
        // AC7
        [Fact]
        public void UpdateSettings_ReturnsBadRequest()
        {
            var result = new Harness().Put(new UpdateSettingsRequestModel
            {
                Additional = new Dictionary<string, object?> { ["Test.Unknown"] = Json("1") },
            });

            result.ShouldBeAssignableTo<BadRequestObjectResult>();
        }
    }

    public class GivenARegisteredBoolSetting
    {
        // AC8
        [Fact]
        public void UpdateSettings_WithAString_ReturnsBadRequest()
        {
            var result = new Harness().Put(new UpdateSettingsRequestModel
            {
                Additional = new Dictionary<string, object?> { ["Test.Flag"] = Json("\"yes\"") },
            });

            result.ShouldBeAssignableTo<BadRequestObjectResult>();
        }
    }

    #endregion
}
