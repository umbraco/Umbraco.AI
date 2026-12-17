// DEC-11 — Images in Automate Decision actions (AC1-AC3, AC7: the actions).
//
// Drives the real "Ask yes/no" action through ExecuteAsync. IAIDecisionService is mocked; media comes from
// mocked IAIUmbracoMediaResolver/IMediaService/IAutomationActionAuthorizer, exactly as RunAgentActionTests
// set them up for Run AI Agent's Attachments. AC4-AC5 are pinned on the shared resolver itself in
// Media/AIMediaAttachmentResolverTests (PLAN T11).
//
// AC2's binding (`${ trigger.mediaKey }`) is resolved by Automate before ExecuteAsync runs, so the action
// sees the trigger's media key; the specs pin that the field accepts bindings and that the resolved key's
// image is sent. "On an OpenAI Decision profile" (AC1) and "a TypeSafe Decision profile" (AC6) are the
// provider behind the service: the mocked service stands in for each, and the real providers are run in
// the T15 smoke.
//
// ASSUMPTIONS (T12 builder confirms/adjusts):
// - The four Decision settings classes gain `string? Images` with a [Field] marked SupportsBindings.
// - Each Decision action gains a public constructor (ActionInfrastructure, IAIDecisionService,
//   IAIExperimentalFeatures, IMediaService, IAIUmbracoMediaResolver, IAutomationActionAuthorizer,
//   ILogger<T>), mirroring RunAgentAction's, and resolves Images images-only into DecisionRequest.Contents.
using System.Reflection;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Umbraco.AI.Automate.Actions;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Media;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Core.Settings;
using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Security;
using Umbraco.Automate.Core.Settings;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit;

#pragma warning disable UMBRACOAI_DECISION
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Automate.Tests.Unit.Actions;

public class DecisionActionImagesTests
{
    private const string NoImagesMessage = "TypeSafe Jev doesn't accept images";

    /// <summary>The action under test with its collaborators, arranged per scenario.</summary>
    private sealed class Rig
    {
        private readonly Mock<IMediaService> _mediaService = new();
        private readonly Mock<IAIUmbracoMediaResolver> _mediaResolver = new();
        private readonly Mock<IAutomationActionAuthorizer> _authorizer = new();

        public Rig()
        {
            _authorizer.Setup(a => a.AuthorizeMediaAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(AutomationAuthorizationResult.Success);
            DecisionService
                .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                .Callback<Action<AIDecisionBuilder>, DecisionRequest, CancellationToken>((_, r, _) => Sent = r)
                .ReturnsAsync((Action<AIDecisionBuilder> _, DecisionRequest r, CancellationToken _) =>
                    new DecisionResponse([new BinaryDecisionAnswer(r.Questions[0].Id, 0.2)]));
        }

        public Mock<IAIDecisionService> DecisionService { get; } = new();

        public DecisionRequest? Sent { get; private set; }

        public Rig WithMedia(Guid key, string mediaType, string name)
        {
            _mediaResolver
                .Setup(r => r.ResolveAsync(key, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIMediaContent { Data = new byte[] { 1, 2, 3 }, MediaType = mediaType, MediaKey = key });
            var media = new Mock<IMedia>();
            media.SetupGet(m => m.Name).Returns(name);
            _mediaService.Setup(m => m.GetById(key)).Returns(media.Object);
            return this;
        }

        public Rig ProviderThrows(Exception exception)
        {
            DecisionService
                .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(exception);
            return this;
        }

        public ActionResult Run(string images)
        {
            var experimental = new Mock<IAIExperimentalFeatures>();
            experimental.Setup(x => x.IsCapabilityEnabled(It.IsAny<Umbraco.AI.Core.Models.AICapability>())).Returns(true);

            var action = new AskYesNoDecisionAction(
                new ActionInfrastructure(new Mock<IEditableModelResolver>().Object),
                DecisionService.Object,
                experimental.Object,
                _mediaService.Object,
                _mediaResolver.Object,
                _authorizer.Object,
                Mock.Of<ILogger<AskYesNoDecisionAction>>());

            return action.ExecuteAsync(
                    new ActionContext
                    {
                        AutomationId = Guid.NewGuid(),
                        RunId = Guid.NewGuid(),
                        StepId = Guid.NewGuid(),
                        ActionAlias = UmbracoAIAutomateConstants.ActionTypes.AskYesNoDecision,
                        Settings = new AskYesNoDecisionSettings { Instructions = "Is this photo off-brand?", Images = images },
                    },
                    CancellationToken.None)
                .GetAwaiter().GetResult();
        }
    }

    #region Happy path

    // AC1
    public class GivenAnImagesFieldWithTwoImageMediaKeys
    {
        private static readonly Guid First = Guid.NewGuid();
        private static readonly Guid Second = Guid.NewGuid();

        private readonly Rig _rig = new Rig().WithMedia(First, "image/png", "Lamp").WithMedia(Second, "image/jpeg", "Sofa");

        public GivenAnImagesFieldWithTwoImageMediaKeys() => _rig.Run($"{First}, {Second}");

        [Fact(Skip = "Pending")]
        public void SendsBothImagesInContents()
            => _rig.Sent!.Contents.OfType<DataContent>().Select(c => c.MediaType).ShouldBe(["image/png", "image/jpeg"]);
    }

    // AC2
    public class GivenAnImagesFieldBoundToTheTriggersMediaKey
    {
        private static readonly Guid TriggerMediaKey = Guid.NewGuid();

        private readonly Rig _rig = new Rig().WithMedia(TriggerMediaKey, "image/png", "Uploaded photo");

        [Fact(Skip = "Pending")]
        public void TheImagesFieldSupportsBindings()
            => typeof(AskYesNoDecisionSettings).GetProperty(nameof(AskYesNoDecisionSettings.Images))!
                .GetCustomAttribute<FieldAttribute>()!.SupportsBindings.ShouldBeTrue();

        [Fact(Skip = "Pending")]
        public void SendsTheImageTheTriggerSupplied()
        {
            // What `${ trigger.mediaKey }` resolves to by the time the action runs.
            _rig.Run(TriggerMediaKey.ToString());

            _rig.Sent!.Contents.OfType<DataContent>().Single().Name.ShouldBe("Uploaded photo");
        }
    }

    #endregion

    #region Sad path

    // AC3
    public class GivenTheImagesFieldNamesAPdf
    {
        private static readonly Guid Pdf = Guid.NewGuid();

        private readonly Rig _rig = new Rig().WithMedia(Pdf, "application/pdf", "Brochure");
        private readonly ActionResult _result;

        public GivenTheImagesFieldNamesAPdf() => _result = _rig.Run(Pdf.ToString());

        [Fact(Skip = "Pending")]
        public void FailsWithAValidationError() => _result.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);

        [Fact(Skip = "Pending")]
        public void SaysTheMediaIsNotAnImage() => _result.Exception!.Message.ShouldContain("an image");

        [Fact(Skip = "Pending")]
        public void MakesNoProviderCall() => _rig.DecisionService.Invocations.ShouldBeEmpty();
    }

    // AC6
    public class GivenATypeSafeProfileAndOneImage
    {
        private static readonly Guid Photo = Guid.NewGuid();

        private readonly ActionResult _result = new Rig()
            .WithMedia(Photo, "image/png", "Hero")
            .ProviderThrows(new AIProviderException(new AIProviderErrorInfo(
                AIProviderErrorCategory.InvalidRequest, NoImagesMessage, ProviderCode: null, NoImagesMessage)))
            .Run(Photo.ToString());

        [Fact(Skip = "Pending")]
        public void FailsTheStep() => _result.Status.ShouldBe(ActionResultStatus.Failed);

        [Fact(Skip = "Pending")]
        public void FailsWithTheProvidersMessage() => _result.Exception!.Message.ShouldContain("accept images");
    }

    #endregion
}
