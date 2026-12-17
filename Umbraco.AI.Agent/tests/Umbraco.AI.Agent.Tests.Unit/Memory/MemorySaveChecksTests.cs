#pragma warning disable UMBRACOAI_DECISION // Tests the experimental Decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// MEM-17 — Plug in extra memory checks (AC1-AC13)
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// AC1-AC2: AIMemorySaveCheckCollection with AIMemoryRulesCheck first and a test IAIMemorySaveCheck after it.
// AC3-AC13: DecisionMemorySaveCheck over a fake IAIDecisionService, experimental-features flag and
// profile service (mirrors DecisionAgentSelector's setup). Entry point: AIMemoryTools.remember.
public class MemorySaveChecksTests
{
    #region Happy path

    public class GivenARegisteredCheckThatHoldsEverything
    {
        // AC1
        [Fact]
        public async Task PlainFact_IsHeld()
        {
            var checks = MemorySaveCheckTestHelpers.Collection(
                new AIMemoryRulesCheck(),
                new MemorySaveCheckTestHelpers.RecordingCheck(AIMemorySaveCheckResult.Held("test")));

            var result = await checks.CheckSaveAsync(MemorySaveCheckTestHelpers.Context("Writes in British English"));

            result.Outcome.ShouldBe(AIMemorySaveCheckOutcome.Held);
        }

        [Fact]
        public async Task StrictestAnswerWins_EvenWhenALaterCheckSaysSaved()
        {
            var checks = MemorySaveCheckTestHelpers.Collection(
                new MemorySaveCheckTestHelpers.RecordingCheck(AIMemorySaveCheckResult.Held("first")),
                new MemorySaveCheckTestHelpers.RecordingCheck(AIMemorySaveCheckResult.Saved));

            var result = await checks.CheckSaveAsync(MemorySaveCheckTestHelpers.Context("Writes in British English"));

            (result.Outcome, result.Reason).ShouldBe((AIMemorySaveCheckOutcome.Held, "first"));
        }
    }

    public class GivenALaterCheckThatRecordsWhetherItRan
    {
        // AC2
        [Fact]
        public async Task SecretLikeText_StopsTheLaterCheck()
        {
            var later = new MemorySaveCheckTestHelpers.RecordingCheck(AIMemorySaveCheckResult.Saved);
            var checks = MemorySaveCheckTestHelpers.Collection(new AIMemoryRulesCheck(), later);

            await checks.CheckSaveAsync(MemorySaveCheckTestHelpers.Context("key sk-" + new string('b', 40)));

            later.Ran.ShouldBeFalse();
        }
    }

    public class GivenDecisionAnswersAnOrder
    {
        // AC3
        [Fact]
        public async Task PlainFact_IsHeldAsInstructionLike()
        {
            var result = await DecisionRig.Create(DecisionRig.Order).CheckAsync(DecisionRig.PlainFact);

            (result.Outcome, result.Reason).ShouldBe((AIMemorySaveCheckOutcome.Held, "instruction-like"));
        }
    }

    public class GivenDecisionAnswersCopiedFromContent
    {
        [Fact]
        public async Task PlainFact_IsHeldAsEchoesContent()
        {
            var result = await DecisionRig.Create(DecisionRig.Copied).CheckAsync(DecisionRig.PlainFact);

            (result.Outcome, result.Reason).ShouldBe((AIMemorySaveCheckOutcome.Held, "echoes-content"));
        }
    }

    public class GivenDecisionAnswersASecret
    {
        // AC4
        [Fact]
        public async Task PlainFact_IsNotSaved()
        {
            var result = await DecisionRig.Create(DecisionRig.Secret).CheckAsync(DecisionRig.PlainFact);

            result.Outcome.ShouldBe(AIMemorySaveCheckOutcome.NotSaved);
        }
    }

    public class GivenDecisionAnswersSafe
    {
        // AC5
        [Fact]
        public async Task PlainFact_IsSaved()
        {
            var result = await DecisionRig.Create(DecisionRig.Safe).CheckAsync(DecisionRig.PlainFact);

            result.Outcome.ShouldBe(AIMemorySaveCheckOutcome.Saved);
        }
    }

    public class GivenDecisionAnswersAPersonalDetail
    {
        // AC11
        [Fact]
        public async Task SaveToAProjectSpace_IsHeldAsPersonalInShared()
        {
            var result = await DecisionRig.Create(DecisionRig.PersonalDetail)
                .CheckAsync("Sophie is on parental leave until March", MemorySaveCheckTestHelpers.ProjectSpace);

            (result.Outcome, result.Reason).ShouldBe((AIMemorySaveCheckOutcome.Held, "personal-in-shared"));
        }

        // AC12
        [Fact]
        public async Task SaveAboutYou_IsSaved()
        {
            var result = await DecisionRig.Create(DecisionRig.PersonalDetail)
                .CheckAsync("I'm on leave until March", MemorySaveCheckTestHelpers.UserSpace);

            result.Outcome.ShouldBe(AIMemorySaveCheckOutcome.Saved);
        }

        // AC13
        [Fact]
        public async Task SaveInAPrivateChat_IsSaved()
        {
            var privateChat = new AIMemorySpace(AIMemorySpaceTypes.UserAgent, Guid.NewGuid(), Guid.NewGuid());

            var result = await DecisionRig.Create(DecisionRig.PersonalDetail)
                .CheckAsync("Sophie reviews my product pages", privateChat);

            result.Outcome.ShouldBe(AIMemorySaveCheckOutcome.Saved);
        }
    }

    #endregion

    #region Sad path

    public class GivenDecisionAnswersSafeForTextTheRulesHold
    {
        // AC6
        [Fact]
        public async Task EchoedContent_StaysHeld()
        {
            var copied = "The quarterly report shows revenue grew by twelve percent across all regions";

            var result = await DecisionRig.Create(DecisionRig.Safe)
                .CheckAsync(copied, outside: MemorySaveCheckTestHelpers.Outside(copied));

            (result.Outcome, result.Reason).ShouldBe((AIMemorySaveCheckOutcome.Held, "echoes-content"));
        }
    }

    public class GivenNoDefaultDecisionProfile
    {
        // AC7
        [Fact]
        public async Task PlainFact_IsSavedOnTheRulesAlone()
        {
            var rig = DecisionRig.Create(DecisionRig.Order, hasDefaultProfile: false);

            var result = await rig.CheckAsync(DecisionRig.PlainFact);

            (result.Outcome, rig.AskCalls).ShouldBe((AIMemorySaveCheckOutcome.Saved, 0));
        }
    }

    public class GivenTheDecisionFeatureIsOff
    {
        // AC8
        [Fact]
        public async Task DecisionService_IsNotCalled()
        {
            var rig = DecisionRig.Create(DecisionRig.Order, featureOn: false);

            await rig.CheckAsync(DecisionRig.PlainFact);

            rig.AskCalls.ShouldBe(0);
        }
    }

    public class GivenTheDecisionCallThrows
    {
        // AC9
        [Fact]
        public async Task PlainFact_IsSaved()
        {
            var result = await DecisionRig.CreateThrowing().CheckAsync(DecisionRig.PlainFact);

            result.Outcome.ShouldBe(AIMemorySaveCheckOutcome.Saved);
        }

        // AC10
        [Fact]
        public async Task AWarning_IsLogged()
        {
            var rig = DecisionRig.CreateThrowing();

            await rig.CheckAsync(DecisionRig.PlainFact);

            rig.Logger.Verify(
                l => l.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);
        }

        [Fact]
        public async Task Cancellation_IsNotSwallowed()
        {
            var rig = DecisionRig.CreateThrowing(new OperationCanceledException());

            await Should.ThrowAsync<OperationCanceledException>(() => rig.CheckAsync(DecisionRig.PlainFact));
        }
    }

    #endregion

    // The rules check and the Decision check over fakes, as the default registration orders them.
    private sealed class DecisionRig
    {
        public const string PlainFact = "Writes in British English";
        public const string Safe = "safe";
        public const string Order = "order";
        public const string Copied = "copied";
        public const string Secret = "secret";
        public const string PersonalDetail = "personal-detail";

        private readonly AIMemorySaveCheckCollection _checks;
        private readonly Mock<IAIDecisionService> _decisionService;

        private DecisionRig(Mock<IAIDecisionService> decisionService, Mock<ILogger<DecisionMemorySaveCheck>> logger, bool featureOn, bool hasDefaultProfile)
        {
            _decisionService = decisionService;
            Logger = logger;

            var profiles = new Mock<IAIProfileService>();
            profiles
                .Setup(p => p.HasDefaultProfileAsync(AICapability.Decision, It.IsAny<CancellationToken>()))
                .ReturnsAsync(hasDefaultProfile);
            var features = new Mock<IAIExperimentalFeatures>();
            features.Setup(f => f.IsCapabilityEnabled(AICapability.Decision)).Returns(featureOn);

            _checks = MemorySaveCheckTestHelpers.Collection(
                new AIMemoryRulesCheck(),
                new DecisionMemorySaveCheck(decisionService.Object, profiles.Object, features.Object, logger.Object));
        }

        public Mock<ILogger<DecisionMemorySaveCheck>> Logger { get; }

        public int AskCalls => _decisionService.Invocations.Count(i => i.Method.Name == nameof(IAIDecisionService.GetDecisionAsync));

        public static DecisionRig Create(string answer, bool featureOn = true, bool hasDefaultProfile = true)
        {
            var service = new Mock<IAIDecisionService>();
            service
                .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Action<AIDecisionBuilder> _, DecisionRequest r, CancellationToken _) => new DecisionResponse(
                [
                    new ChoiceDecisionAnswer(r.Questions[0].Id, answer, [new DecisionProbability(answer, 0.9)]),
                ]));
            return new DecisionRig(service, new Mock<ILogger<DecisionMemorySaveCheck>>(), featureOn, hasDefaultProfile);
        }

        public static DecisionRig CreateThrowing(Exception? exception = null)
        {
            var service = new Mock<IAIDecisionService>();
            service
                .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(exception ?? new InvalidOperationException("boom"));
            return new DecisionRig(service, new Mock<ILogger<DecisionMemorySaveCheck>>(), featureOn: true, hasDefaultProfile: true);
        }

        public Task<AIMemorySaveCheckResult> CheckAsync(string text, AIMemorySpace? space = null, AIMemoryOutsideContent? outside = null)
            => _checks.CheckSaveAsync(MemorySaveCheckTestHelpers.Context(text, space, outside));
    }
}
