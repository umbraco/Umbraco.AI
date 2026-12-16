#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DEC-9 — Agent, guardrail and grader callers keep working (AC4, AC8: the Decision judge grader).
//
// Drives the real DecisionJudgeGrader through its public GradeAsync, with the real schema-builder/model-
// resolver infrastructure, as DecisionJudgeGraderTests does. Only IAIDecisionService and
// IAIExperimentalFeatures are mocked.
//
// "Today's grade" for 0.3 against the default pass threshold 0.7: not passed, score 0.3, not an error.
//
// ASSUMPTION (T2 builder confirms/adjusts): the grader calls
// IAIDecisionService.GetDecisionAsync(Action<AIDecisionBuilder>, DecisionRequest, CancellationToken)
// with one BinaryDecisionQuestion.

using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Core.Tests;
using Umbraco.AI.Core.Tests.Graders;

namespace Umbraco.AI.Tests.Unit.Tests.Graders;

public class DecisionJudgeGraderOnMeaiTypesTests
{
    private static AITestGraderResult Grade(Func<DecisionRequest, DecisionAnswer> answer)
    {
        var decisionService = new Mock<IAIDecisionService>();
        decisionService
            .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Action<AIDecisionBuilder> _, DecisionRequest r, CancellationToken _) => new DecisionResponse([answer(r)]));
        var experimental = new Mock<IAIExperimentalFeatures>();
        experimental.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(true);

        var grader = new DecisionJudgeGrader(
            decisionService.Object,
            experimental.Object,
            new AITestGraderInfrastructure(
                new AIEditableModelSchemaBuilder(),
                new AIEditableModelResolver(new ConfigurationBuilder().Build())));

        return grader.GradeAsync(
                new AITestTranscript { RunId = Guid.NewGuid(), FinalOutput = JsonSerializer.SerializeToElement("hello") },
                new AITestOutcome { OutputValue = "hello" },
                new AITestGraderConfig
                {
                    Id = Guid.NewGuid(),
                    GraderTypeId = "decision-judge",
                    Name = "Decision Judge",
                    Config = JsonSerializer.SerializeToElement(new { evaluationCriteria = "Is polite" }),
                },
                CancellationToken.None)
            .GetAwaiter().GetResult();
    }

    #region Happy path

    // AC4
    public class GivenTrueProbability03
    {
        private readonly AITestGraderResult _result = Grade(r => new BinaryDecisionAnswer(r.Questions[0].Id, 0.3));

        [Fact]
        public void DoesNotPass() => _result.Passed.ShouldBeFalse();

        [Fact]
        public void ScoresTheProbability() => _result.Score.ShouldBe(0.3);

        [Fact]
        public void IsNotAnError() => _result.IsError.ShouldBeFalse();
    }

    #endregion

    #region Sad path

    // AC8
    public class GivenTheModelReturnsUnanswered
    {
        private readonly AITestGraderResult _result = Grade(r => new UnansweredDecisionAnswer(r.Questions[0].Id, DecisionKind.Binary)
        {
            Reason = DecisionUnansweredReason.Refusal,
        });

        [Fact(Skip = "Pending")]
        public void ReportsAnError() => _result.IsError.ShouldBeTrue();
    }

    #endregion
}
