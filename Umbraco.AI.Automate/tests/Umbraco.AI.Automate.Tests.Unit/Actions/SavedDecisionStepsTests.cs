// DEC-10 — Saved Automate decisions keep working (AC1-AC6).
//
// Drives the real Decision actions through ExecuteAsync with IAIDecisionService mocked, as
// DecisionActionsTests and AskDecisionsActionTests do. AC1 deserializes settings saved before the
// upgrade, in the editor's camelCase JSON shape with Automate's settings convention (camelCase,
// case-insensitive), and runs each action on them.
//
// The mocked service answers by reading the request it was sent, so question ids, candidate ids and
// level ids are whatever the action chose (positional level ids "0", "1", ... per SPEC R17).
//
// ASSUMPTIONS (T10 builder confirms/adjusts): every Decision action calls
// IAIDecisionService.GetDecisionAsync(Action<AIDecisionBuilder>, DecisionRequest, CancellationToken);
// action constructors are as on v19/dev today (T12 adds the media resolver; it updates the Create*
// helpers below in one place).
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Umbraco.AI.Automate.Actions;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Media;
using Umbraco.AI.Core.Settings;
using Umbraco.Automate.Core.Actions;
using Umbraco.Cms.Core.Services;
using Umbraco.Automate.Core.Security;
using Umbraco.Automate.Core.Settings;
using Xunit;

#pragma warning disable UMBRACOAI_DECISION // Decision API is experimental; tests exercise it on purpose
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Automate.Tests.Unit.Actions;

public class SavedDecisionStepsTests
{
    private static readonly JsonSerializerOptions SettingsJson = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    private static readonly ActionInfrastructure Infrastructure = new(new Mock<IEditableModelResolver>().Object);

    private static IAIExperimentalFeatures DecisionOn()
    {
        var experimental = new Mock<IAIExperimentalFeatures>();
        experimental.Setup(x => x.IsCapabilityEnabled(It.IsAny<Umbraco.AI.Core.Models.AICapability>())).Returns(true);
        return experimental.Object;
    }

    private static Mock<IAIDecisionService> ServiceAnswering(Func<DecisionQuestion, DecisionAnswer> answer)
    {
        var service = new Mock<IAIDecisionService>();
        service
            .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Action<AIDecisionBuilder> _, DecisionRequest r, CancellationToken _) =>
                new DecisionResponse(r.Questions.Select(answer).ToList()));
        return service;
    }

    /// <summary>A valid answer for any question, by kind.</summary>
    private static DecisionAnswer AnyValidAnswer(DecisionQuestion question) => question switch
    {
        ChoiceDecisionQuestion c => new ChoiceDecisionAnswer(
            c.Id, c.Candidates[0].Id, c.Candidates.Select(x => new DecisionProbability(x.Id, 1.0 / c.Candidates.Count)).ToList()),
        ScoreDecisionQuestion s => new ScoreDecisionAnswer(
            s.Id, 0, s.Levels.Select((l, i) => new DecisionProbability(l.Id, i == 0 ? 1.0 : 0.0)).ToList()),
        _ => new BinaryDecisionAnswer(question.Id, 0.7),
    };

    private static AskYesNoDecisionAction CreateYesNo(Mock<IAIDecisionService> service)
        => new(Infrastructure, service.Object, DecisionOn(), Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskYesNoDecisionAction>>());

    private static AskChoiceDecisionAction CreateChoice(Mock<IAIDecisionService> service)
        => new(Infrastructure, service.Object, DecisionOn(), Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskChoiceDecisionAction>>());

    private static AskScoreDecisionAction CreateScore(Mock<IAIDecisionService> service)
        => new(Infrastructure, service.Object, DecisionOn(), Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskScoreDecisionAction>>());

    private static AskDecisionsAction CreateDecisions(Mock<IAIDecisionService> service)
        => new(Infrastructure, service.Object, DecisionOn(), Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskDecisionsAction>>());

    private static ActionContext Context(string alias, object settings) => new()
    {
        AutomationId = Guid.NewGuid(),
        RunId = Guid.NewGuid(),
        StepId = Guid.NewGuid(),
        ActionAlias = alias,
        Settings = settings,
    };

    #region Happy path

    // AC1 — settings saved before the upgrade, one per action.
    public class GivenAnAutomationSavedBeforeTheUpgrade
    {
        private const string SavedYesNo = """
            { "instructions": "Is this spam?", "context": "Buy cheap pills now", "trueCriteria": "Promotional",
              "falseCriteria": "Genuine", "threshold": 0.6, "profileId": null }
            """;

        private const string SavedChoice = """
            { "instructions": "Which topic?", "context": "Our office opens Monday",
              "options": [ { "key": "news", "value": "News" }, { "key": "blog" } ], "profileId": null }
            """;

        private const string SavedScore = """
            { "instructions": "How good?", "context": "A short article", "levels": [ "Low", "Medium", "High" ], "profileId": null }
            """;

        private const string SavedDecisions = """
            { "context": "My order", "profileId": null, "questions": [
                { "kind": "binary", "alias": "refund", "instructions": "Refund requested?", "threshold": 0.5 },
                { "kind": "choice", "alias": "category", "instructions": "What about?", "options": [ { "key": "billing" }, { "key": "shipping" } ] },
                { "kind": "score", "alias": "mood", "instructions": "How frustrated?", "levels": [ "calm", "concerned", "angry" ] } ] }
            """;

        private static Task<ActionResult> RunAsync(IAction action, string alias, object settings)
            => action.ExecuteAsync(Context(alias, settings), CancellationToken.None);

        [Fact]
        public async Task TheYesNoStepRuns()
            => (await RunAsync(
                    CreateYesNo(ServiceAnswering(AnyValidAnswer)),
                    UmbracoAIAutomateConstants.ActionTypes.AskYesNoDecision,
                    JsonSerializer.Deserialize<AskYesNoDecisionSettings>(SavedYesNo, SettingsJson)!))
                .Status.ShouldBe(ActionResultStatus.Success);

        [Fact]
        public async Task ThePickOneStepRuns()
            => (await RunAsync(
                    CreateChoice(ServiceAnswering(AnyValidAnswer)),
                    UmbracoAIAutomateConstants.ActionTypes.AskChoiceDecision,
                    JsonSerializer.Deserialize<AskChoiceDecisionSettings>(SavedChoice, SettingsJson)!))
                .Status.ShouldBe(ActionResultStatus.Success);

        [Fact]
        public async Task TheScoreStepRuns()
            => (await RunAsync(
                    CreateScore(ServiceAnswering(AnyValidAnswer)),
                    UmbracoAIAutomateConstants.ActionTypes.AskScoreDecision,
                    JsonSerializer.Deserialize<AskScoreDecisionSettings>(SavedScore, SettingsJson)!))
                .Status.ShouldBe(ActionResultStatus.Success);

        [Fact]
        public async Task TheAskQuestionsStepRuns()
            => (await RunAsync(
                    CreateDecisions(ServiceAnswering(AnyValidAnswer)),
                    UmbracoAIAutomateConstants.ActionTypes.AskDecisions,
                    JsonSerializer.Deserialize<AskDecisionsSettings>(SavedDecisions, SettingsJson)!))
                .Status.ShouldBe(ActionResultStatus.Success);
    }

    // AC2
    public class GivenAYesNoStepWithThreshold06AndProbability07
    {
        private readonly AskYesNoDecisionOutput _output = (AskYesNoDecisionOutput)CreateYesNo(
                ServiceAnswering(q => new BinaryDecisionAnswer(q.Id, 0.7)))
            .ExecuteAsync(
                Context(UmbracoAIAutomateConstants.ActionTypes.AskYesNoDecision, new AskYesNoDecisionSettings { Instructions = "Is this spam?", Threshold = 0.6 }),
                CancellationToken.None)
            .GetAwaiter().GetResult().OutputData!;

        [Fact]
        public void OutputsAnswerTrue() => _output.Answer.ShouldBeTrue();

        [Fact]
        public void OutputsProbability07() => _output.Probability.ShouldBe(0.7);
    }

    // AC3
    public class GivenAChoiceStepAndAModelReturningConfidence091
    {
        private readonly AskChoiceDecisionOutput _output = (AskChoiceDecisionOutput)CreateChoice(
                ServiceAnswering(q => new ChoiceDecisionAnswer(
                    q.Id, "blog", [new DecisionProbability("news", 0.09), new DecisionProbability("blog", 0.91)])
                {
                    AdditionalProperties = new AdditionalPropertiesDictionary { ["confidence"] = 0.91 },
                }))
            .ExecuteAsync(
                Context(UmbracoAIAutomateConstants.ActionTypes.AskChoiceDecision, new AskChoiceDecisionSettings
                {
                    Instructions = "Which topic?",
                    Options = [new AskChoiceDecisionOption { Key = "news" }, new AskChoiceDecisionOption { Key = "blog" }],
                }),
                CancellationToken.None)
            .GetAwaiter().GetResult().OutputData!;

        [Fact]
        public void OutputsTheSelectedOptionKeyAsChoice() => _output.Choice.ShouldBe("blog");

        [Fact]
        public void OutputsTheConfidence() => _output.Confidence.ShouldBe(0.91);
    }

    // AC4
    public class GivenAScoreStepWithLevelsLowMediumHighAndScore18
    {
        private readonly AskScoreDecisionOutput _output = (AskScoreDecisionOutput)CreateScore(
                ServiceAnswering(q => new ScoreDecisionAnswer(
                    q.Id, 1.8, ((ScoreDecisionQuestion)q).Levels.Select((l, i) => new DecisionProbability(l.Id, i == 2 ? 0.8 : 0.1)).ToList())))
            .ExecuteAsync(
                Context(UmbracoAIAutomateConstants.ActionTypes.AskScoreDecision, new AskScoreDecisionSettings
                {
                    Instructions = "How good?",
                    Levels = ["Low", "Medium", "High"],
                }),
                CancellationToken.None)
            .GetAwaiter().GetResult().OutputData!;

        [Fact]
        public void OutputsScore18() => _output.Score.ShouldBe(1.8);

        [Fact]
        public void OutputsLevelHigh() => _output.Level.ShouldBe("High");
    }

    #endregion

    #region Sad path

    // AC5
    public class GivenASingleQuestionStepAndTheModelRefuses
    {
        private const string Instructions = "Is this person lying?";

        private readonly ActionResult _result = CreateYesNo(
                ServiceAnswering(q => new UnansweredDecisionAnswer(q.Id, DecisionKind.Binary) { Reason = DecisionUnansweredReason.Refusal }))
            .ExecuteAsync(
                Context(UmbracoAIAutomateConstants.ActionTypes.AskYesNoDecision, new AskYesNoDecisionSettings { Instructions = Instructions }),
                CancellationToken.None)
            .GetAwaiter().GetResult();

        [Fact]
        public void FailsTheStep() => _result.Status.ShouldBe(ActionResultStatus.Failed);

        [Fact]
        public void FailsWithAValidationError() => _result.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);

        [Fact]
        public void NamesTheQuestion() => _result.Exception!.Message.ShouldContain(Instructions);

        [Fact]
        public void NamesTheReason() => _result.Exception!.Message.ShouldContain("refusal");
    }

    // AC6
    public class GivenAnAskQuestionsStepWithTwoQuestionsOneUnanswered
    {
        private readonly ActionResult _result = CreateDecisions(
                ServiceAnswering(q => q is ChoiceDecisionQuestion
                    ? new UnansweredDecisionAnswer(q.Id, DecisionKind.Choice) { Reason = DecisionUnansweredReason.Refusal }
                    : new BinaryDecisionAnswer(q.Id, 0.9)))
            .ExecuteAsync(
                Context(UmbracoAIAutomateConstants.ActionTypes.AskDecisions, new AskDecisionsSettings
                {
                    Context = "My order never arrived",
                    Questions =
                    [
                        new() { Kind = "binary", Alias = "refund", Instructions = "Refund requested?", Threshold = 0.5 },
                        new()
                        {
                            Kind = "choice",
                            Alias = "category",
                            Instructions = "What about?",
                            Options = [new AskChoiceDecisionOption { Key = "billing" }, new AskChoiceDecisionOption { Key = "shipping" }],
                        },
                    ],
                }),
                CancellationToken.None)
            .GetAwaiter().GetResult();

        private JsonElement Category => JsonSerializer.SerializeToElement(_result.OutputData, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            .GetProperty("category");

        [Fact]
        public void SucceedsTheStep() => _result.Status.ShouldBe(ActionResultStatus.Success);

        [Fact]
        public void OutputsAnsweredFalseForTheUnansweredQuestion() => Category.GetProperty("answered").GetBoolean().ShouldBeFalse();

        [Fact]
        public void OutputsAnEmptyChoiceForTheUnansweredQuestion() => Category.GetProperty("choice").ValueKind.ShouldBe(JsonValueKind.Null);

        [Fact]
        public void OutputsAnEmptyConfidenceForTheUnansweredQuestion() => Category.GetProperty("confidence").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    #endregion
}
