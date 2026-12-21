using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Web.Api.Management.Settings.Controllers;
using Umbraco.AI.Web.Api.Management.Settings.Mapping;
using Umbraco.AI.Web.Api.Management.Settings.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;

namespace Umbraco.AI.Tests.Unit.Api.Management.Settings;

// PersonalContextEnabled is a kill switch: true turns it on, false turns it off, and a missing value
// keeps whatever is saved, so an older client can never undo an admin's "off".
public class UpdateSettingsPersonalContextTests
{
    private static UmbracoMapper CreateMapper() => new(
        new MapDefinitionCollection(() => new IMapDefinition[] { new SettingsMapDefinition() }),
        Umbraco.AI.Tests.Common.TestCoreScopeProvider.Create(),
        NullLogger<UmbracoMapper>.Instance);

    private static async Task<bool> SaveAsync(bool? requested, bool saved)
    {
        AISettings? savedByController = null;
        var settingsService = new Mock<IAISettingsService>();
        settingsService
            .Setup(x => x.GetSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AISettings { PersonalContextEnabled = saved });
        settingsService
            .Setup(x => x.SaveSettingsAsync(It.IsAny<AISettings>(), It.IsAny<CancellationToken>()))
            .Callback((AISettings s, CancellationToken _) => savedByController = s)
            .ReturnsAsync((AISettings s, CancellationToken _) => s);

        var controller = new UpdateSettingsController(settingsService.Object, Mock.Of<IAIProfileService>(), CreateMapper());

        var result = await controller.UpdateSettings(new UpdateSettingsRequestModel { PersonalContextEnabled = requested });

        result.ShouldBeOfType<OkObjectResult>();
        return savedByController!.PersonalContextEnabled;
    }

    [Fact]
    public async Task UpdateSettings_WithTrue_TurnsItOnWhenSavedOff()
        => (await SaveAsync(requested: true, saved: false)).ShouldBeTrue();

    [Fact]
    public async Task UpdateSettings_WithFalse_TurnsItOffWhenSavedOn()
        => (await SaveAsync(requested: false, saved: true)).ShouldBeFalse();

    [Fact]
    public async Task UpdateSettings_WithMissingValue_KeepsSavedOff()
        => (await SaveAsync(requested: null, saved: false)).ShouldBeFalse();

    [Fact]
    public async Task UpdateSettings_WithMissingValue_KeepsSavedOn()
        => (await SaveAsync(requested: null, saved: true)).ShouldBeTrue();
}
