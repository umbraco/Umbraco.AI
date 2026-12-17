// DEC-11 — Images in Automate Decision actions (AC4-AC6: the shared media resolver).
//
// Drives the real internal AIMediaAttachmentResolver (extracted from RunAgentAction.ResolveAttachmentsAsync
// in PLAN T11) in images-only mode, the way the Decision actions call it, with IMediaService,
// IAIUmbracoMediaResolver and IAutomationActionAuthorizer mocked as RunAgentActionTests does. "Before any
// provider call" holds because a failure here means the action never builds a DecisionRequest; the action
// specs in Actions/DecisionActionImagesTests pin that for AC3.
//
// ASSUMPTIONS (T11 builder confirms/adjusts):
// - internal sealed class Umbraco.AI.Automate.Media.AIMediaAttachmentResolver(IMediaService,
//   IAIUmbracoMediaResolver, IAutomationActionAuthorizer)
// - Task<(IReadOnlyList<AIContent> Attachments, ActionResult? Failure)> ResolveAsync(
//       string? references, bool imagesOnly, CancellationToken cancellationToken)
// - limits as Run AI Agent's today: 10 files, 20 MB combined.
// - An unreadable media item is an Authentication error for every caller, as Run AI Agent reports it
//   today (STORIES.md DEC-11 AC5, SPEC R15).
using Moq;
using Shouldly;
using Umbraco.AI.Automate.Media;
using Umbraco.AI.Core.Media;
using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Security;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace Umbraco.AI.Automate.Tests.Unit.Media;

public class AIMediaAttachmentResolverTests
{
    private sealed class Rig
    {
        private readonly Mock<IMediaService> _mediaService = new();
        private readonly Mock<IAIUmbracoMediaResolver> _mediaResolver = new();
        private readonly Mock<IAutomationActionAuthorizer> _authorizer = new();

        public Rig()
            => _authorizer.Setup(a => a.AuthorizeMediaAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(AutomationAuthorizationResult.Success);

        public Rig WithImage(Guid key, int size = 3)
        {
            _mediaResolver
                .Setup(r => r.ResolveAsync(key, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIMediaContent { Data = new byte[size], MediaType = "image/png", MediaKey = key });
            var media = new Mock<IMedia>();
            media.SetupGet(m => m.Name).Returns($"Image {key:N}");
            _mediaService.Setup(m => m.GetById(key)).Returns(media.Object);
            return this;
        }

        public Rig Missing(Guid key)
        {
            _mediaResolver
                .Setup(r => r.ResolveAsync(key, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((AIMediaContent?)null);
            return this;
        }

        public Rig Unreadable(Guid key)
        {
            _authorizer.Setup(a => a.AuthorizeMediaAsync(key, It.IsAny<CancellationToken>()))
                .ReturnsAsync(AutomationAuthorizationResult.Fail("The service account can't read this media."));
            return this;
        }

        public ActionResult? Failure(string references)
            => new AIMediaAttachmentResolver(_mediaService.Object, _mediaResolver.Object, _authorizer.Object)
                .ResolveAsync(references, imagesOnly: true, CancellationToken.None)
                .GetAwaiter().GetResult().Failure;
    }

    #region Sad path

    // AC4
    public class GivenAMediaKeyThatDoesNotExist
    {
        private static readonly Guid Key = Guid.NewGuid();

        private readonly ActionResult? _failure = new Rig().Missing(Key).Failure(Key.ToString());

        [Fact(Skip = "Pending")]
        public void FailsWithAValidationError() => _failure!.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);
    }

    // AC4
    public class GivenAMediaKeyTheServiceAccountCannotRead
    {
        private static readonly Guid Key = Guid.NewGuid();

        private readonly ActionResult? _failure = new Rig().WithImage(Key).Unreadable(Key).Failure(Key.ToString());

        [Fact(Skip = "Pending")]
        public void FailsWithAnAuthenticationError() => _failure!.ErrorCategory.ShouldBe(StepRunErrorCategory.Authentication);
    }

    // AC5
    public class GivenElevenImages
    {
        private readonly ActionResult? _failure;

        public GivenElevenImages()
        {
            var keys = Enumerable.Range(0, 11).Select(_ => Guid.NewGuid()).ToList();
            var rig = new Rig();
            keys.ForEach(k => rig.WithImage(k));
            _failure = rig.Failure(string.Join(",", keys));
        }

        [Fact(Skip = "Pending")]
        public void FailsWithAValidationError() => _failure!.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);

        [Fact(Skip = "Pending")]
        public void NamesTheLimit() => _failure!.Exception!.Message.ShouldContain("10");
    }

    // AC5
    public class GivenImagesOver20MbCombined
    {
        private static readonly Guid First = Guid.NewGuid();
        private static readonly Guid Second = Guid.NewGuid();
        private const int HalfPlusOne = (20 * 1024 * 1024 / 2) + 1;

        private readonly ActionResult? _failure = new Rig()
            .WithImage(First, HalfPlusOne)
            .WithImage(Second, HalfPlusOne)
            .Failure($"{First}\n{Second}");

        [Fact(Skip = "Pending")]
        public void FailsWithAValidationError() => _failure!.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);

        [Fact(Skip = "Pending")]
        public void NamesTheLimit() => _failure!.Exception!.Message.ShouldContain("20 MB");
    }

    #endregion
}
