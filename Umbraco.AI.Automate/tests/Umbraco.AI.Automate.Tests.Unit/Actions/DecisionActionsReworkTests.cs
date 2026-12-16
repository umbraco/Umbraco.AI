// DR-9 — Branch automations on a decision (AC1, AC1b, AC3b, AC8): the reworked single-question actions.
//
// The actions call IAIDecisionService.GetDecisionAsync(Action<AIDecisionBuilder>, DecisionRequest,
// CancellationToken) with M.E.AI's decision types.
// AskYesNoDecisionSettings gains Threshold (double, default 0.5); AskYesNoDecisionOutput loses Confidence.
// Supersedes the yes/no output scenario in DecisionActionsTests that asserts Confidence.
//
// Also covers (added in review follow-up): Context sent as state for Ask pick-one/Ask score,
// Threshold = NaN, Choice/Score Confidence staying null when the provider reports none, and the
// Ask score nearest-level rounding (including the away-from-zero midpoint case) with three levels.
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Umbraco.AI.Automate.Actions;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Media;
using Umbraco.AI.Core.Settings;
using static Umbraco.AI.Automate.Tests.Unit.Actions.DecisionServiceSetup;
using Umbraco.Automate.Core.Actions;
using Umbraco.Cms.Core.Services;
using Umbraco.Automate.Core.Security;
using Umbraco.Automate.Core.Settings;
using Xunit;

#pragma warning disable UMBRACOAI_DECISION
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Automate.Tests.Unit.Actions;

public class DecisionActionsReworkTests
{
    private readonly Mock<IAIDecisionService> _decisionServiceMock = new();
    private readonly Mock<IAIExperimentalFeatures> _experimentalMock = new();
    private readonly ActionInfrastructure _infrastructure = new(new Mock<IEditableModelResolver>().Object);

    public DecisionActionsReworkTests()
    {
        _experimentalMock.Setup(x => x.IsCapabilityEnabled(It.IsAny<Umbraco.AI.Core.Models.AICapability>())).Returns(true);
    }

    #region Scenario: "Ask yes/no" and the provider answers true-probability 0.9

    [Fact]
    public async Task AskYesNo_OutputsAnswerTrueAtTheDefaultThreshold()
    {
        SetupBinary(0.9);

        var result = await CreateYesNo().ExecuteAsync(YesNoContext(new AskYesNoDecisionSettings { Instructions = "Is this spam?" }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskYesNoDecisionOutput>().Answer.ShouldBeTrue();
    }

    [Fact]
    public async Task AskYesNo_OutputsTheProbability()
    {
        SetupBinary(0.9);

        var result = await CreateYesNo().ExecuteAsync(YesNoContext(new AskYesNoDecisionSettings { Instructions = "Is this spam?" }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskYesNoDecisionOutput>().Probability.ShouldBe(0.9);
    }

    [Fact]
    public void AskYesNoOutput_HasNoConfidence()
        => typeof(AskYesNoDecisionOutput).GetProperty("Confidence").ShouldBeNull();

    #endregion

    #region Scenario: "Ask yes/no" with Threshold 0.95 and the provider answers 0.9

    [Fact]
    public async Task AskYesNo_AboveTheProbability_OutputsAnswerFalse()
    {
        SetupBinary(0.9);

        var result = await CreateYesNo().ExecuteAsync(
            YesNoContext(new AskYesNoDecisionSettings { Instructions = "Is this spam?", Threshold = 0.95 }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskYesNoDecisionOutput>().Answer.ShouldBeFalse();
    }

    #endregion

    #region Scenario: Context is sent as the request's state

    [Fact]
    public async Task AskYesNo_SendsContextAsState()
    {
        var sent = new List<(Action<AIDecisionBuilder> Configure, DecisionRequest Request)>();
        _decisionServiceMock.Records(sent, r => new DecisionResponse([Binary(r.Questions[0].Id, 0.9)]));

        await CreateYesNo().ExecuteAsync(
            YesNoContext(new AskYesNoDecisionSettings { Instructions = "Is this spam?", Context = "some text" }), CancellationToken.None);

        sent[0].Request.State!.Value.GetString().ShouldBe("some text");
    }

    [Fact]
    public async Task AskChoice_SendsContextAsState()
    {
        var sent = new List<(Action<AIDecisionBuilder> Configure, DecisionRequest Request)>();
        _decisionServiceMock.Records(sent, r => new DecisionResponse([Choice(r.Questions[0].Id, "a")]));

        await CreateChoice().ExecuteAsync(
            ChoiceContext(new AskChoiceDecisionSettings
            {
                Instructions = "Pick",
                Context = "some text",
                Options = [new AskChoiceDecisionOption { Key = "a" }, new AskChoiceDecisionOption { Key = "b" }],
            }), CancellationToken.None);

        sent[0].Request.State!.Value.GetString().ShouldBe("some text");
    }

    [Fact]
    public async Task AskScore_SendsContextAsState()
    {
        var sent = new List<(Action<AIDecisionBuilder> Configure, DecisionRequest Request)>();
        _decisionServiceMock.Records(sent, r => new DecisionResponse([Score(r.Questions[0].Id, 0.0)]));

        await CreateScore().ExecuteAsync(
            ScoreContext(new AskScoreDecisionSettings { Instructions = "Rate", Context = "some text", Levels = ["low", "high"] }), CancellationToken.None);

        sent[0].Request.State!.Value.GetString().ShouldBe("some text");
    }

    #endregion

    #region Sad path: "Ask yes/no" with Threshold 1.5 or NaN

    [Fact]
    public async Task AskYesNo_WithThresholdOutOfRange_FailsWithValidation()
    {
        SetupBinary(0.9);

        var result = await CreateYesNo().ExecuteAsync(
            YesNoContext(new AskYesNoDecisionSettings { Instructions = "Is this spam?", Threshold = 1.5 }), CancellationToken.None);

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);
    }

    [Fact]
    public async Task AskYesNo_WithThresholdOutOfRange_DoesNotCallProvider()
    {
        SetupBinary(0.9);

        await CreateYesNo().ExecuteAsync(
            YesNoContext(new AskYesNoDecisionSettings { Instructions = "Is this spam?", Threshold = 1.5 }), CancellationToken.None);

        _decisionServiceMock.VerifyNeverCalled();
    }

    [Fact]
    public async Task AskYesNo_WithThresholdNaN_FailsWithValidation()
    {
        SetupBinary(0.9);

        var result = await CreateYesNo().ExecuteAsync(
            YesNoContext(new AskYesNoDecisionSettings { Instructions = "Is this spam?", Threshold = double.NaN }), CancellationToken.None);

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);
    }

    #endregion

    #region Scenario: "Ask pick-one"/"Ask score" Confidence is empty when the provider reports none

    [Fact]
    public async Task AskChoice_OutputsNullConfidence_WhenProviderGivesNone()
    {
        _decisionServiceMock.Answers(q => Choice(q.Id, "a"));

        var result = await CreateChoice().ExecuteAsync(
            ChoiceContext(new AskChoiceDecisionSettings
            {
                Instructions = "Pick",
                Options = [new AskChoiceDecisionOption { Key = "a" }, new AskChoiceDecisionOption { Key = "b" }],
            }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskChoiceDecisionOutput>().Confidence.ShouldBeNull();
    }

    [Fact]
    public async Task AskScore_OutputsNullConfidence_WhenProviderGivesNone()
    {
        _decisionServiceMock.Answers(q => Score(q.Id, 1.0));

        var result = await CreateScore().ExecuteAsync(
            ScoreContext(new AskScoreDecisionSettings { Instructions = "Rate", Levels = ["low", "high"] }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskScoreDecisionOutput>().Confidence.ShouldBeNull();
    }

    #endregion

    #region Scenario: "Ask score" levels get positional ids

    [Fact]
    public async Task AskScore_SendsPositionalLevelIds()
    {
        var sent = new List<(Action<AIDecisionBuilder> Configure, DecisionRequest Request)>();
        _decisionServiceMock.Records(sent, r => new DecisionResponse([Score(r.Questions[0].Id, 0.0)]));

        await CreateScore().ExecuteAsync(
            ScoreContext(new AskScoreDecisionSettings { Instructions = "Rate", Levels = ["low", "mid", "high"] }), CancellationToken.None);

        ((ScoreDecisionQuestion)sent[0].Request.Questions[0]).Levels.Select(l => l.Id).ShouldBe(["0", "1", "2"]);
    }

    [Fact]
    public async Task AskScore_WithTwoLevelsWorded_TheSame_KeepsThemApart()
    {
        var sent = new List<(Action<AIDecisionBuilder> Configure, DecisionRequest Request)>();
        _decisionServiceMock.Records(sent, r => new DecisionResponse([Score(r.Questions[0].Id, 0.0)]));

        await CreateScore().ExecuteAsync(
            ScoreContext(new AskScoreDecisionSettings { Instructions = "Rate", Levels = ["same", "same"] }), CancellationToken.None);

        ((ScoreDecisionQuestion)sent[0].Request.Questions[0]).Levels.Select(l => l.Id).Distinct().Count().ShouldBe(2);
    }

    #endregion

    #region Scenario: "Ask score" when the provider gives only probabilities

    [Fact]
    public async Task AskScore_WithNoScoreButProbabilities_OutputsTheExpectedScore()
    {
        _decisionServiceMock.Answers(q => new ScoreDecisionAnswer(
            q.Id, null, [new DecisionProbability("0", 0.0), new DecisionProbability("1", 0.0), new DecisionProbability("2", 1.0)]));

        var result = await CreateScore().ExecuteAsync(
            ScoreContext(new AskScoreDecisionSettings { Instructions = "Rate", Levels = ["low", "mid", "high"] }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskScoreDecisionOutput>().Score.ShouldBe(2.0);
    }

    [Fact]
    public async Task AskScore_WithNoScoreAndNoProbabilities_FailsWithValidation()
    {
        _decisionServiceMock.Answers(q => new ScoreDecisionAnswer(q.Id, null, []));

        var result = await CreateScore().ExecuteAsync(
            ScoreContext(new AskScoreDecisionSettings { Instructions = "Rate", Levels = ["low", "high"] }), CancellationToken.None);

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);
    }

    #endregion

    #region Scenario: "Ask score" picks the nearest of three levels, rounding midpoints away from zero

    [Fact]
    public async Task AskScore_WithThreeLevels_RoundsDownToNearestLevel()
    {
        _decisionServiceMock.Answers(q => Score(q.Id, 1.4));

        var result = await CreateScore().ExecuteAsync(
            ScoreContext(new AskScoreDecisionSettings { Instructions = "Rate", Levels = ["low", "mid", "high"] }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskScoreDecisionOutput>().Level.ShouldBe("mid");
    }

    [Fact]
    public async Task AskScore_WithThreeLevels_RoundsUpToNearestLevel()
    {
        _decisionServiceMock.Answers(q => Score(q.Id, 1.6));

        var result = await CreateScore().ExecuteAsync(
            ScoreContext(new AskScoreDecisionSettings { Instructions = "Rate", Levels = ["low", "mid", "high"] }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskScoreDecisionOutput>().Level.ShouldBe("high");
    }

    [Fact]
    public async Task AskScore_AtAMidpoint_RoundsAwayFromZero()
    {
        _decisionServiceMock.Answers(q => Score(q.Id, 0.5));

        var result = await CreateScore().ExecuteAsync(
            ScoreContext(new AskScoreDecisionSettings { Instructions = "Rate", Levels = ["low", "mid", "high"] }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskScoreDecisionOutput>().Level.ShouldBe("mid");
    }

    #endregion

    private void SetupBinary(double trueProbability)
        => _decisionServiceMock.Answers(q => Binary(q.Id, trueProbability));

    private AskYesNoDecisionAction CreateYesNo()
        => new(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskYesNoDecisionAction>>());

    private AskChoiceDecisionAction CreateChoice()
        => new(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskChoiceDecisionAction>>());

    private AskScoreDecisionAction CreateScore()
        => new(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskScoreDecisionAction>>());

    private static ActionContext YesNoContext(AskYesNoDecisionSettings settings)
        => new()
        {
            AutomationId = Guid.NewGuid(),
            RunId = Guid.NewGuid(),
            StepId = Guid.NewGuid(),
            ActionAlias = UmbracoAIAutomateConstants.ActionTypes.AskYesNoDecision,
            Settings = settings,
        };

    private static ActionContext ChoiceContext(AskChoiceDecisionSettings settings)
        => new()
        {
            AutomationId = Guid.NewGuid(),
            RunId = Guid.NewGuid(),
            StepId = Guid.NewGuid(),
            ActionAlias = UmbracoAIAutomateConstants.ActionTypes.AskChoiceDecision,
            Settings = settings,
        };

    private static ActionContext ScoreContext(AskScoreDecisionSettings settings)
        => new()
        {
            AutomationId = Guid.NewGuid(),
            RunId = Guid.NewGuid(),
            StepId = Guid.NewGuid(),
            ActionAlias = UmbracoAIAutomateConstants.ActionTypes.AskScoreDecision,
            Settings = settings,
        };
}
