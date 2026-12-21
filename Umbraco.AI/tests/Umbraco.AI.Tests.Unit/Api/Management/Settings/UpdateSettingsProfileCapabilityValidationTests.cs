using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Tests.Common.Builders;
using Umbraco.AI.Tests.Unit.Api.Management;
using Umbraco.AI.Web.Api.Management.Settings.Controllers;
using Umbraco.AI.Web.Api.Management.Settings.Mapping;
using Umbraco.AI.Web.Api.Management.Settings.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;

namespace Umbraco.AI.Tests.Unit.Api.Management.Settings;

// UpdateSettingsController validates that every non-null default-profile slot references a profile
// that both exists and has the capability the slot requires, before anything is saved.
public class UpdateSettingsProfileCapabilityValidationTests
{
    private static UmbracoMapper CreateMapper() => new(
        new MapDefinitionCollection(() => new IMapDefinition[] { new SettingsMapDefinition() }),
        global::Umbraco.AI.Tests.Common.TestCoreScopeProvider.Create(),
        NullLogger<UmbracoMapper>.Instance);

    public static IEnumerable<object[]> AllSlots()
    {
        yield return new object[]
        {
            "DefaultChatProfileId", AICapability.Chat,
            (Action<UpdateSettingsRequestModel, Guid?>)((m, id) => m.DefaultChatProfileId = id),
        };
        yield return new object[]
        {
            "DefaultEmbeddingProfileId", AICapability.Embedding,
            (Action<UpdateSettingsRequestModel, Guid?>)((m, id) => m.DefaultEmbeddingProfileId = id),
        };
        yield return new object[]
        {
            "DefaultSpeechToTextProfileId", AICapability.SpeechToText,
            (Action<UpdateSettingsRequestModel, Guid?>)((m, id) => m.DefaultSpeechToTextProfileId = id),
        };
        yield return new object[]
        {
            "DefaultImageGenerationProfileId", AICapability.ImageGeneration,
            (Action<UpdateSettingsRequestModel, Guid?>)((m, id) => m.DefaultImageGenerationProfileId = id),
        };
        yield return new object[]
        {
            "DefaultDecisionProfileId", AICapability.Decision,
            (Action<UpdateSettingsRequestModel, Guid?>)((m, id) => m.DefaultDecisionProfileId = id),
        };
        yield return new object[]
        {
            "DefaultExtractionProfileId", AICapability.Extraction,
            (Action<UpdateSettingsRequestModel, Guid?>)((m, id) => m.DefaultExtractionProfileId = id),
        };
        yield return new object[]
        {
            "ClassifierChatProfileId", AICapability.Chat,
            (Action<UpdateSettingsRequestModel, Guid?>)((m, id) => m.ClassifierChatProfileId = id),
        };
    }

    private static (UpdateSettingsController Controller, Mock<IAISettingsService> SettingsService, Mock<IAIProfileService> ProfileService)
        CreateController()
    {
        var settingsService = new Mock<IAISettingsService>();
        settingsService
            .Setup(x => x.GetSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AISettings());
        settingsService
            .Setup(x => x.SaveSettingsAsync(It.IsAny<AISettings>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AISettings s, CancellationToken _) => s);

        var profileService = new Mock<IAIProfileService>();
        var controller = new UpdateSettingsController(settingsService.Object, profileService.Object, CreateMapper());
        return (controller, settingsService, profileService);
    }

    [Theory]
    [MemberData(nameof(AllSlots))]
    public async Task UpdateSettings_WithWrongCapabilityProfileInSlot_Returns400BadRequest(
        string slotName, AICapability requiredCapability, Action<UpdateSettingsRequestModel, Guid?> setSlot)
    {
        var (controller, _, profileService) = CreateController();
        var profileId = Guid.NewGuid();
        var wrongCapability = requiredCapability == AICapability.Chat ? AICapability.Embedding : AICapability.Chat;
        profileService
            .Setup(x => x.GetProfileAsync(profileId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProfileBuilder().WithId(profileId).WithCapability(wrongCapability).Build());

        var requestModel = new UpdateSettingsRequestModel();
        setSlot(requestModel, profileId);

        var result = await controller.UpdateSettings(requestModel);

        result.ShouldBeOfType<BadRequestObjectResult>();
        _ = slotName; // only used to label the Theory case
    }

    [Theory]
    [MemberData(nameof(AllSlots))]
    public async Task UpdateSettings_WithNonExistentProfileIdInSlot_Returns400BadRequest(
        string slotName, AICapability requiredCapability, Action<UpdateSettingsRequestModel, Guid?> setSlot)
    {
        var (controller, _, profileService) = CreateController();
        var profileId = Guid.NewGuid();
        profileService
            .Setup(x => x.GetProfileAsync(profileId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProfile?)null);

        var requestModel = new UpdateSettingsRequestModel();
        setSlot(requestModel, profileId);

        var result = await controller.UpdateSettings(requestModel);

        result.ShouldBeOfType<BadRequestObjectResult>();
        _ = requiredCapability;
        _ = slotName;
    }

    [Theory]
    [MemberData(nameof(AllSlots))]
    public async Task UpdateSettings_WithMatchingCapabilityProfileInSlot_SavesSettings(
        string slotName, AICapability requiredCapability, Action<UpdateSettingsRequestModel, Guid?> setSlot)
    {
        var (controller, settingsService, profileService) = CreateController();
        var profileId = Guid.NewGuid();
        profileService
            .Setup(x => x.GetProfileAsync(profileId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProfileBuilder().WithId(profileId).WithCapability(requiredCapability).Build());

        var requestModel = new UpdateSettingsRequestModel();
        setSlot(requestModel, profileId);

        var result = await controller.UpdateSettings(requestModel);

        result.ShouldBeOfType<OkObjectResult>();
        _ = settingsService;
        _ = slotName;
    }

    [Fact]
    public async Task UpdateSettings_WithNullProfileId_ClearsTheSlotWithoutValidation()
    {
        var (controller, _, profileService) = CreateController();

        var result = await controller.UpdateSettings(new UpdateSettingsRequestModel { DefaultChatProfileId = null });

        result.ShouldBeOfType<OkObjectResult>();
        profileService.Verify(x => x.GetProfileAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateSettings_WhenASlotFailsValidation_SavesNothing()
    {
        var (controller, settingsService, profileService) = CreateController();
        var profileId = Guid.NewGuid();
        profileService
            .Setup(x => x.GetProfileAsync(profileId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProfileBuilder().WithId(profileId).WithCapability(AICapability.Embedding).Build());

        await controller.UpdateSettings(new UpdateSettingsRequestModel { DefaultChatProfileId = profileId });

        settingsService.Verify(
            x => x.SaveSettingsAsync(It.IsAny<AISettings>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task UpdateSettings_WhenASlotFailsValidation_MapsToProblemDetailsNamingTheSlot()
    {
        var (controller, _, profileService) = CreateController();
        var profileId = Guid.NewGuid();
        profileService
            .Setup(x => x.GetProfileAsync(profileId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProfileBuilder().WithId(profileId).WithCapability(AICapability.Embedding).Build());

        var result = await controller.UpdateSettings(new UpdateSettingsRequestModel { DefaultChatProfileId = profileId });

        var badRequestResult = result.ShouldBeOfType<BadRequestObjectResult>();
        var problemDetails = badRequestResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Detail.ShouldContain("DefaultChatProfileId");
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAControllerBuiltThroughItsObsoleteConstructor : IDisposable
    {
        private readonly IServiceProvider? _previous = StaticServiceProvider.Instance;

        public void Dispose() => StaticServiceProvider.Instance = _previous!;

        [Fact]
        public async Task StillValidatesViaTheServiceLocatorResolvedProfileService()
        {
            var settingsService = new Mock<IAISettingsService>();
            settingsService
                .Setup(x => x.GetSettingsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AISettings());
            settingsService
                .Setup(x => x.SaveSettingsAsync(It.IsAny<AISettings>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((AISettings s, CancellationToken _) => s);

            var profileId = Guid.NewGuid();
            var profileService = new Mock<IAIProfileService>();
            profileService
                .Setup(x => x.GetProfileAsync(profileId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIProfileBuilder().WithId(profileId).WithCapability(AICapability.Embedding).Build());

            var services = new Mock<IServiceProvider>();
            services.Setup(x => x.GetService(typeof(IAIProfileService))).Returns(profileService.Object);
            StaticServiceProvider.Instance = services.Object;

#pragma warning disable CS0618 // Exercises the obsolete constructor on purpose
            var controller = new UpdateSettingsController(settingsService.Object, CreateMapper());
#pragma warning restore CS0618

            // A wrong-capability profile (Embedding) in the Chat slot still gets rejected, proving
            // the service-locator-resolved IAIProfileService is wired up and actually consulted.
            var result = await controller.UpdateSettings(new UpdateSettingsRequestModel { DefaultChatProfileId = profileId });

            result.ShouldBeOfType<BadRequestObjectResult>();
        }
    }
}
