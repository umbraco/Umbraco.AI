// MEM-22 — Memory and personal context settings move with Deploy (AC1-AC4, AC7-AC10, AC13)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Deploy.Artifacts;
using Umbraco.AI.Deploy.Configuration;
using Umbraco.AI.Deploy.Connectors.ServiceConnectors;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Deploy;
using Umbraco.Deploy.Infrastructure.Serialization;

using Xunit;

namespace Umbraco.AI.Deploy.Tests.Unit.Connectors.ServiceConnectors;

// Real entry point: UmbracoAISettingsServiceConnector's GetArtifactAsync (export) and ProcessAsync
// pass 3 (import), against a settings service fake that behaves like the core one: reads return
// registered keys only, saves throw for an unregistered key or a wrong-typed value.
public class SettingsMemoryDeployTests
{
    private const string MemoryEnabled = "Agent.Memory.Enabled";
    private const string PersonalMemory = "Agent.Memory.PersonalMemory";

    private static readonly GuidUdi SettingsUdi = new(UmbracoAIConstants.UdiEntityType.Settings, AISettings.SettingsId);

    private static AISettingDefinition[] MemoryDefinitions() =>
    [
        new(MemoryEnabled, typeof(bool), true),
        new(PersonalMemory, typeof(string), "Off")
    ];

    private static UmbracoAISettingsServiceConnector CreateConnector(
        IAISettingsService settingsService,
        IAIProfileService? profileService = null,
        params AISettingDefinition[] registered)
    {
        var accessor = new Mock<UmbracoAIDeploySettingsAccessor>(MockBehavior.Strict, null!);
        accessor.Setup(x => x.Settings).Returns(new UmbracoAIDeploySettings());
        var provider = new Mock<IAISettingsProvider>();
        provider.Setup(x => x.GetDefinitions()).Returns(registered);
        return new UmbracoAISettingsServiceConnector(
            settingsService,
            profileService ?? Mock.Of<IAIProfileService>(),
            accessor.Object,
            new AISettingsProviderCollection(() => [provider.Object]),
            NullLogger<UmbracoAISettingsServiceConnector>.Instance);
    }

    private static async Task ImportAsync(UmbracoAISettingsServiceConnector connector, IAISettingsService service, AISettingsArtifact artifact)
    {
        var state = new ArtifactDeployState<AISettingsArtifact, AISettings>(
            artifact, await service.GetSettingsAsync(), connector, 3);
        await connector.ProcessAsync(state, Mock.Of<IDeployContext>(), 3);
    }

    // Two server instances share one store; each caches its reads, and a save clears every
    // instance's cache (what the distributed cache refresher does for the core service).
    private sealed class FakeSettingsStore
    {
        public AISettings Stored = new();
        public List<FakeSettingsService> Servers { get; } = [];
    }

    private sealed class FakeSettingsService(FakeSettingsStore store, AISettingDefinition[] definitions) : IAISettingsService
    {
        private AISettings? _cache;

        public FakeSettingsStore Store { get; } = store;

        public void Refresh() => _cache = null;

        public Task<AISettings> GetSettingsAsync(CancellationToken cancellationToken = default)
        {
            if (_cache is null)
            {
                var copy = new AISettings
                {
                    PersonalContextEnabled = Store.Stored.PersonalContextEnabled,
                    DefaultChatProfileId = Store.Stored.DefaultChatProfileId,
                    AdditionalValues = definitions.ToDictionary(
                        d => d.Key,
                        d => Store.Stored.AdditionalValues.TryGetValue(d.Key, out var v) ? v : d.DefaultValue)
                };
                _cache = copy;
            }

            return Task.FromResult(_cache);
        }

        public Task<AISettings> SaveSettingsAsync(AISettings settings, CancellationToken cancellationToken = default)
        {
            var normalized = new Dictionary<string, object?>();
            foreach (var (key, raw) in settings.AdditionalValues)
            {
                var definition = definitions.FirstOrDefault(d => d.Key == key)
                    ?? throw new AISettingsValidationException($"'{key}' is not a registered setting.");
                normalized[key] = definition.TryConvert(raw, out var value)
                    ? value
                    : throw new AISettingsValidationException($"'{key}' must be a {definition.Type.Name}.");
            }

            settings.AdditionalValues = normalized;
            Store.Stored = settings;
            foreach (var server in Store.Servers)
            {
                server.Refresh();
            }

            return Task.FromResult(settings);
        }

        public async Task<T?> GetSettingValueAsync<T>(string key, CancellationToken cancellationToken = default)
        {
            var settings = await GetSettingsAsync(cancellationToken);
            return settings.AdditionalValues.TryGetValue(key, out var value) && value is T typed ? typed : default;
        }
    }

    private static FakeSettingsService CreateService(FakeSettingsStore store, params AISettingDefinition[] definitions)
    {
        var service = new FakeSettingsService(store, definitions);
        store.Servers.Add(service);
        return service;
    }

    #region Happy path

    public class GivenThePersonalContextSwitchIsOff
    {
        // AC1
        [Fact]
        public async Task Export_CarriesPersonalContextEnabledFalse()
        {
            var connector = CreateConnector(Mock.Of<IAISettingsService>());

            var artifact = await connector.GetArtifactAsync(SettingsUdi, new AISettings { PersonalContextEnabled = false });

            artifact.ShouldNotBeNull();
            artifact.PersonalContextEnabled.ShouldBe(false);
        }
    }

    public class GivenAnArtifactWithPersonalContextEnabledFalse
    {
        // AC2
        [Fact]
        public async Task Import_SetsPersonalContextEnabledFalse()
        {
            var service = CreateService(new FakeSettingsStore());
            var connector = CreateConnector(service);

            await ImportAsync(connector, service, new AISettingsArtifact(SettingsUdi) { PersonalContextEnabled = false });

            (await service.GetSettingsAsync()).PersonalContextEnabled.ShouldBeFalse();
        }
    }

    public class GivenAnAddOnSettingIsSaved
    {
        // AC3
        [Fact]
        public async Task Export_CarriesTheAddOnValue()
        {
            var connector = CreateConnector(Mock.Of<IAISettingsService>(), null, MemoryDefinitions());
            var settings = new AISettings
            {
                AdditionalValues = new Dictionary<string, object?> { [MemoryEnabled] = false, [PersonalMemory] = "Off" }
            };

            var artifact = await connector.GetArtifactAsync(SettingsUdi, settings);

            artifact.ShouldNotBeNull();
            artifact.Additional.ShouldNotBeNull();
            artifact.Additional[MemoryEnabled].ShouldBe(false);
            artifact.Additional[PersonalMemory].ShouldBe("Off");
        }

        // Round-trips the whole artifact through Deploy's own serializer, as a real transfer does.
        [Fact]
        public async Task Artifact_RoundTripsThroughDeploysSerializer()
        {
            UdiParser.RegisterUdiType(UmbracoAIConstants.UdiEntityType.Settings, UdiType.GuidUdi);
            var definitions = new AISettingDefinition[]
            {
                new(MemoryEnabled, typeof(bool), true),
                new(PersonalMemory, typeof(string), "Off"),
                new("Agent.Memory.Retention", typeof(int), 0),
                new("Agent.Memory.Note", typeof(string), null)
            };
            var service = CreateService(new FakeSettingsStore(), definitions);
            var connector = CreateConnector(service, null, definitions);
            var exported = await connector.GetArtifactAsync(
                SettingsUdi,
                new AISettings
                {
                    PersonalContextEnabled = false,
                    AdditionalValues = new Dictionary<string, object?>
                    {
                        [MemoryEnabled] = false,
                        [PersonalMemory] = "OptIn",
                        ["Agent.Memory.Retention"] = 30,
                        ["Agent.Memory.Note"] = null
                    }
                });

            var json = ArtifactJsonConvert.SerializeObject(exported!);
            var roundTripped = (AISettingsArtifact)ArtifactJsonConvert.DeserializeObject(json)!;

            roundTripped.PersonalContextEnabled.ShouldBe(false);
            roundTripped.Additional.ShouldNotBeNull();
            roundTripped.Additional.Keys.ShouldBe(
                [MemoryEnabled, PersonalMemory, "Agent.Memory.Retention", "Agent.Memory.Note"],
                ignoreOrder: true);
            roundTripped.Additional[MemoryEnabled].ShouldBeOfType<JsonElement>().GetBoolean().ShouldBeFalse();
            roundTripped.Additional[PersonalMemory].ShouldBeOfType<JsonElement>().GetString().ShouldBe("OptIn");
            roundTripped.Additional["Agent.Memory.Retention"].ShouldBeOfType<JsonElement>().GetInt32().ShouldBe(30);
            roundTripped.Additional["Agent.Memory.Note"].ShouldBeNull();

            await ImportAsync(connector, service, roundTripped);

            var saved = await service.GetSettingsAsync();
            saved.PersonalContextEnabled.ShouldBeFalse();
            (await service.GetSettingValueAsync<bool>(MemoryEnabled)).ShouldBeFalse();
            (await service.GetSettingValueAsync<string>(PersonalMemory)).ShouldBe("OptIn");
            (await service.GetSettingValueAsync<int>("Agent.Memory.Retention")).ShouldBe(30);
        }

        // An artifact written before these fields existed has none of them in its JSON.
        [Fact]
        public async Task OlderArtifactJson_ImportsWithoutChangingTheTarget()
        {
            UdiParser.RegisterUdiType(UmbracoAIConstants.UdiEntityType.Settings, UdiType.GuidUdi);
            var store = new FakeSettingsStore
            {
                Stored = new AISettings
                {
                    PersonalContextEnabled = false,
                    AdditionalValues = new Dictionary<string, object?> { [MemoryEnabled] = false }
                }
            };
            var service = CreateService(store, MemoryDefinitions());
            var connector = CreateConnector(service, null, MemoryDefinitions());
            var olderJson = ArtifactJsonConvert.SerializeObject(new AISettingsArtifact(SettingsUdi) { DisclosureNoticeMode = "Off" });

            var older = (AISettingsArtifact)ArtifactJsonConvert.DeserializeObject(olderJson)!;
            older.PersonalContextEnabled.ShouldBeNull();
            await ImportAsync(connector, service, older);

            (await service.GetSettingsAsync()).PersonalContextEnabled.ShouldBeFalse();
            (await service.GetSettingValueAsync<bool>(MemoryEnabled)).ShouldBeFalse();
        }
    }

    public class GivenAnArtifactWithAnAddOnValueAndTheAddOnInstalled
    {
        // AC4
        [Fact]
        public async Task Import_SavesTheAddOnValue()
        {
            var service = CreateService(new FakeSettingsStore(), MemoryDefinitions());
            var connector = CreateConnector(service, null, MemoryDefinitions());
            var artifact = new AISettingsArtifact(SettingsUdi)
            {
                Additional = new Dictionary<string, object?> { [PersonalMemory] = "OptIn" }
            };

            await ImportAsync(connector, service, artifact);

            (await service.GetSettingValueAsync<string>(PersonalMemory)).ShouldBe("OptIn");
        }

        // A deserialized artifact carries JsonElement values.
        [Fact]
        public async Task Import_HandlesJsonElementValues()
        {
            var service = CreateService(new FakeSettingsStore(), MemoryDefinitions());
            var connector = CreateConnector(service, null, MemoryDefinitions());
            var artifact = new AISettingsArtifact(SettingsUdi)
            {
                Additional = new Dictionary<string, object?>
                {
                    [MemoryEnabled] = JsonDocument.Parse("false").RootElement,
                    [PersonalMemory] = JsonDocument.Parse("\"OptIn\"").RootElement
                }
            };

            await ImportAsync(connector, service, artifact);

            (await service.GetSettingValueAsync<bool>(MemoryEnabled)).ShouldBeFalse();
            (await service.GetSettingValueAsync<string>(PersonalMemory)).ShouldBe("OptIn");
        }

        [Fact]
        public async Task Import_PrefersTheExactKey_WhenTwoRegisteredKeysDifferOnlyByCase()
        {
            AISettingDefinition[] definitions = [new("Agent.X", typeof(string), "a"), new("agent.x", typeof(string), "b")];
            var service = CreateService(new FakeSettingsStore(), definitions);
            var connector = CreateConnector(service, null, definitions);
            var artifact = new AISettingsArtifact(SettingsUdi)
            {
                Additional = new Dictionary<string, object?> { ["agent.x"] = "changed" }
            };

            await ImportAsync(connector, service, artifact);

            (await service.GetSettingValueAsync<string>("agent.x")).ShouldBe("changed");
            (await service.GetSettingValueAsync<string>("Agent.X")).ShouldBe("a");
        }

        [Fact]
        public async Task Import_MatchesKeysIgnoringCase()
        {
            var service = CreateService(new FakeSettingsStore(), MemoryDefinitions());
            var connector = CreateConnector(service, null, MemoryDefinitions());
            var artifact = new AISettingsArtifact(SettingsUdi)
            {
                Additional = new Dictionary<string, object?> { ["agent.memory.enabled"] = false }
            };

            await ImportAsync(connector, service, artifact);

            (await service.GetSettingValueAsync<bool>(MemoryEnabled)).ShouldBeFalse();
        }
    }

    public class GivenALoadBalancedTarget
    {
        // AC13. The core service's refresh-on-save is covered by its own tests; here two instances
        // over one store model two servers, and the import must go through SaveSettingsAsync.
        [Fact]
        public async Task Import_RefreshesEveryServersSettings()
        {
            var store = new FakeSettingsStore();
            var first = CreateService(store, MemoryDefinitions());
            var second = CreateService(store, MemoryDefinitions());
            (await second.GetSettingValueAsync<bool>(MemoryEnabled)).ShouldBeTrue();
            var connector = CreateConnector(first, null, MemoryDefinitions());

            await ImportAsync(connector, first, new AISettingsArtifact(SettingsUdi)
            {
                Additional = new Dictionary<string, object?> { [MemoryEnabled] = false }
            });

            (await second.GetSettingValueAsync<bool>(MemoryEnabled)).ShouldBeFalse();
        }
    }

    #endregion

    #region Sad path

    public class GivenAnOlderArtifactWithNoPersonalContextValue
    {
        // AC7
        [Fact]
        public async Task Import_KeepsTheTargetsSwitch()
        {
            var store = new FakeSettingsStore { Stored = new AISettings { PersonalContextEnabled = false } };
            var service = CreateService(store);
            var connector = CreateConnector(service);

            await ImportAsync(connector, service, new AISettingsArtifact(SettingsUdi) { PersonalContextEnabled = null });

            (await service.GetSettingsAsync()).PersonalContextEnabled.ShouldBeFalse();
        }
    }

    public class GivenAnOlderArtifactWithNoAdditionalMap
    {
        [Fact]
        public async Task Import_KeepsTheTargetsAddOnValues()
        {
            var store = new FakeSettingsStore
            {
                Stored = new AISettings { AdditionalValues = new Dictionary<string, object?> { [MemoryEnabled] = false } }
            };
            var service = CreateService(store, MemoryDefinitions());
            var connector = CreateConnector(service, null, MemoryDefinitions());

            await ImportAsync(connector, service, new AISettingsArtifact(SettingsUdi) { Additional = null });

            (await service.GetSettingValueAsync<bool>(MemoryEnabled)).ShouldBeFalse();
        }
    }

    public class GivenAnAddOnKeyTheTargetHasNotRegistered
    {
        private readonly Guid _chatProfileId;
        private readonly FakeSettingsService _service;
        private readonly Task _import;

        // Arrange: artifact.Additional = { "Agent.Memory.Enabled": false } plus a default chat
        // profile; the target registers no add-on settings.
        public GivenAnAddOnKeyTheTargetHasNotRegistered()
        {
            var profiles = new Mock<IAIProfileService>();
            var chatProfile = new AIProfile
            {
                Alias = "chat",
                Name = "Chat",
                Capability = Umbraco.AI.Core.Models.AICapability.Chat,
                Model = new Umbraco.AI.Core.Models.AIModelRef("openai", "gpt-4"),
                ConnectionId = Guid.NewGuid()
            };
            _chatProfileId = chatProfile.Id;
            profiles.Setup(x => x.GetProfileAsync(_chatProfileId, It.IsAny<CancellationToken>())).ReturnsAsync(chatProfile);
            _service = CreateService(new FakeSettingsStore());
            var connector = CreateConnector(_service, profiles.Object);
            _import = ImportAsync(connector, _service, new AISettingsArtifact(SettingsUdi)
            {
                DefaultChatProfileUdi = new GuidUdi(UmbracoAIConstants.UdiEntityType.Profile, _chatProfileId),
                Additional = new Dictionary<string, object?> { [MemoryEnabled] = false }
            });
        }

        // AC8
        [Fact]
        public async Task Import_StoresNoValueForTheKey()
        {
            await _import;

            _service.Store.Stored.AdditionalValues.ShouldNotContainKey(MemoryEnabled);
        }

        // AC9
        [Fact]
        public async Task Import_StillSetsTheDefaultChatProfile()
        {
            await _import;

            _service.Store.Stored.DefaultChatProfileId.ShouldBe(_chatProfileId);
        }
    }

    public class GivenAnAddOnValueOfTheWrongType
    {
        // AC10
        [Fact]
        public async Task Import_KeepsTheTargetsValue()
        {
            var service = CreateService(new FakeSettingsStore(), MemoryDefinitions());
            var connector = CreateConnector(service, null, MemoryDefinitions());
            var artifact = new AISettingsArtifact(SettingsUdi)
            {
                Additional = new Dictionary<string, object?>
                {
                    [MemoryEnabled] = JsonDocument.Parse("\"yes\"").RootElement,
                    [PersonalMemory] = "OptIn"
                }
            };

            await ImportAsync(connector, service, artifact);

            (await service.GetSettingValueAsync<bool>(MemoryEnabled)).ShouldBeTrue();
            (await service.GetSettingValueAsync<string>(PersonalMemory)).ShouldBe("OptIn");
        }
    }

    #endregion
}
