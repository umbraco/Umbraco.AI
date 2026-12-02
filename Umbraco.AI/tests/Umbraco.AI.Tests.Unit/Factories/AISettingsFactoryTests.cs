using Umbraco.AI.Core.Settings;
using Umbraco.AI.Persistence.Settings;

namespace Umbraco.AI.Tests.Unit.Factories;

public class AISettingsFactoryTests
{
    [Fact]
    public void BuildDomain_WithNoDisclosureRow_DefaultsToAlways()
    {
        // Existing installs have no row until settings are next saved.
        var settings = AISettingsFactory.BuildDomain([]);

        settings.DisclosureNoticeMode.ShouldBe(AIDisclosureNoticeMode.Always);
    }

    [Theory]
    [InlineData(AIDisclosureNoticeMode.Always)]
    [InlineData(AIDisclosureNoticeMode.Dismissible)]
    [InlineData(AIDisclosureNoticeMode.Off)]
    public void DisclosureNoticeMode_RoundTripsThroughEntities(AIDisclosureNoticeMode mode)
    {
        var entities = AISettingsFactory.BuildEntities(
            new AISettings { DisclosureNoticeMode = mode }, [], userId: null).ToList();

        var settings = AISettingsFactory.BuildDomain(entities);

        settings.DisclosureNoticeMode.ShouldBe(mode);
    }

    [Fact]
    public void BuildDomain_WithNoStoredRows_HasPersonalContextOn()
        => AISettingsFactory.BuildDomain([]).PersonalContextEnabled.ShouldBeTrue();

    [Fact]
    public void BuildDomain_WithUnreadablePersonalContextValue_KeepsItOn()
    {
        var entities = new[]
        {
            new AISettingsEntity { Id = Guid.NewGuid(), Key = nameof(AISettings.PersonalContextEnabled), Value = "not-a-bool" },
        };

        AISettingsFactory.BuildDomain(entities).PersonalContextEnabled.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PersonalContextEnabled_RoundTripsThroughEntities(bool enabled)
    {
        var entities = AISettingsFactory.BuildEntities(
            new AISettings { PersonalContextEnabled = enabled }, [], userId: null).ToList();

        AISettingsFactory.BuildDomain(entities).PersonalContextEnabled.ShouldBe(enabled);
    }

    [Fact]
    public void BuildDomain_WithUnreadableDisclosureValue_FallsBackToAlways()
    {
        var entities = new[]
        {
            new AISettingsEntity { Id = Guid.NewGuid(), Key = nameof(AISettings.DisclosureNoticeMode), Value = "not-a-mode" },
        };

        var settings = AISettingsFactory.BuildDomain(entities);

        settings.DisclosureNoticeMode.ShouldBe(AIDisclosureNoticeMode.Always);
    }

    private static readonly Dictionary<string, AISettingDefinition> Flag = new()
    {
        ["Test.Flag"] = new AISettingDefinition("Test.Flag", typeof(bool), true),
    };

    [Fact]
    public void BuildDomain_LeavesOutRowsNoDefinitionRegisters()
    {
        var entities = new[]
        {
            new AISettingsEntity { Id = Guid.NewGuid(), Key = "Test.Flag", Value = "False" },
            new AISettingsEntity { Id = Guid.NewGuid(), Key = "Old.Addon.Flag", Value = "True" },
        };

        var settings = AISettingsFactory.BuildDomain(entities, Flag);

        settings.AdditionalValues.ShouldBe(new Dictionary<string, object?> { ["Test.Flag"] = false });
    }

    [Fact]
    public void BuildEntities_DoesNotWriteKeysNoDefinitionRegisters()
    {
        var settings = new AISettings();
        settings.AdditionalValues["Test.Flag"] = false;
        settings.AdditionalValues["Old.Addon.Flag"] = true;

        var keys = AISettingsFactory.BuildEntities(settings, [], userId: null, Flag).Select(e => e.Key).ToList();

        keys.ShouldContain("Test.Flag");
        keys.ShouldNotContain("Old.Addon.Flag");
    }
}
