using Microsoft.Extensions.Logging.Abstractions;

using Umbraco.AI.Core.Settings;
using Umbraco.AI.Web.Api.Management.Settings.Mapping;
using Umbraco.AI.Web.Api.Management.Settings.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;

namespace Umbraco.AI.Tests.Unit.Api.Management.Settings;

public class SettingsMapDefinitionTests
{
    [Theory]
    [InlineData("Always", AIDisclosureNoticeMode.Always)]
    [InlineData("Dismissible", AIDisclosureNoticeMode.Dismissible)]
    [InlineData("off", AIDisclosureNoticeMode.Off)]
    public void ParseDisclosureNoticeMode_WithKnownValue_ReturnsMode(string value, AIDisclosureNoticeMode expected)
        => SettingsMapDefinition.ParseDisclosureNoticeMode(value).ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Sometimes")]
    [InlineData("5")]
    public void ParseDisclosureNoticeMode_WithMissingOrUnknownValue_FallsBackToAlways(string? value)
        // A bad value must never switch the notice off.
        => SettingsMapDefinition.ParseDisclosureNoticeMode(value).ShouldBe(AIDisclosureNoticeMode.Always);

    private static UmbracoMapper CreateMapper() => new(
        new MapDefinitionCollection(() => new IMapDefinition[] { new SettingsMapDefinition() }),
        Umbraco.AI.Tests.Common.TestCoreScopeProvider.Create(),
        NullLogger<UmbracoMapper>.Instance);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MapFromUpdateRequest_PersonalContextEnabled_CarriesExplicitValue(bool requested)
        // Resolving a missing value to the saved one is the controller's job, not the mapper's.
        => CreateMapper().Map<AISettings>(new UpdateSettingsRequestModel { PersonalContextEnabled = requested })!
            .PersonalContextEnabled.ShouldBe(requested);

    [Fact]
    public void MapToResponse_CarriesPersonalContextEnabled()
        => CreateMapper().Map<SettingsResponseModel>(new AISettings { PersonalContextEnabled = false })!
            .PersonalContextEnabled.ShouldBeFalse();
}
