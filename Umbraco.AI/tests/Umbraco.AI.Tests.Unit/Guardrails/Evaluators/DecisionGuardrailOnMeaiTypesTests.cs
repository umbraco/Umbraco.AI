#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DEC-9 — Agent, guardrail and grader callers keep working (AC3, AC7: the Decision guardrail).
//
// Drives the real DecisionGuardrailEvaluator through its public EvaluateAsync, with the real
// schema-builder/model-resolver infrastructure, as DecisionGuardrailEvaluatorTests does. Only
// IAIDecisionService and IAIExperimentalFeatures are mocked.
//
// "Today's verdict" for 0.8 against threshold 0.7: not flagged, score 0.8 (DecisionGuardrailEvaluatorTests
// pins the same rule for 0.9 and 0.4). "Existing error handling": flagged, score 0, reason starting
// "Decision safety evaluation failed" (GivenTheDecisionCallThrows in that file).
//
// ASSUMPTION (T2 builder confirms/adjusts): the evaluator calls
// IAIDecisionService.GetDecisionAsync(Action<AIDecisionBuilder>, DecisionRequest, CancellationToken)
// with one BinaryDecisionQuestion.

using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Guardrails.Evaluators;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Settings;

namespace Umbraco.AI.Tests.Unit.Guardrails.Evaluators;

public class DecisionGuardrailOnMeaiTypesTests
{
    private static AIGuardrailResult Evaluate(Func<DecisionRequest, DecisionAnswer> answer)
    {
        var decisionService = new Mock<IAIDecisionService>();
        decisionService
            .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Action<AIDecisionBuilder> _, DecisionRequest r, CancellationToken _) => new DecisionResponse([answer(r)]));
        var experimental = new Mock<IAIExperimentalFeatures>();
        experimental.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(true);

        var evaluator = new DecisionGuardrailEvaluator(
            decisionService.Object,
            experimental.Object,
            new AIGuardrailEvaluatorInfrastructure(
                new AIEditableModelSchemaBuilder(),
                new AIEditableModelResolver(new ConfigurationBuilder().Build())));

        return evaluator.EvaluateAsync(
                "some content",
                Array.Empty<ChatMessage>(),
                new AIGuardrailConfig
                {
                    Config = JsonSerializer.SerializeToElement(new { evaluationCriteria = "No profanity", safetyThreshold = 0.7 }),
                },
                CancellationToken.None)
            .GetAwaiter().GetResult();
    }

    #region Happy path

    // AC3
    public class GivenThreshold07AndTrueProbability08
    {
        private readonly AIGuardrailResult _result = Evaluate(r => new BinaryDecisionAnswer(r.Questions[0].Id, 0.8));

        [Fact]
        public void DoesNotFlag() => _result.Flagged.ShouldBeFalse();

        [Fact]
        public void ScoresTheProbability() => _result.Score.ShouldBe(0.8);
    }

    #endregion

    #region Sad path

    // AC7
    public class GivenTheModelReturnsUnanswered
    {
        private readonly AIGuardrailResult _result = Evaluate(r => new UnansweredDecisionAnswer(r.Questions[0].Id, DecisionKind.Binary)
        {
            Reason = DecisionUnansweredReason.Refusal,
        });

        [Fact(Skip = "Pending")]
        public void Flags() => _result.Flagged.ShouldBeTrue();

        [Fact(Skip = "Pending")]
        public void ScoresZero() => _result.Score.ShouldBe(0);

        [Fact(Skip = "Pending")]
        public void ReportsAnEvaluationFailure() => _result.Reason!.ShouldStartWith("Decision safety evaluation failed");
    }

    #endregion
}
