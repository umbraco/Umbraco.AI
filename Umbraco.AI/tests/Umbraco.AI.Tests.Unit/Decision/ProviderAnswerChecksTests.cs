#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DR-15 — Provider answers are complete and consistent (AC1-AC9).
//
// The checks live in AIErrorClassifyingDecisionClient, inside tracking, so every spec goes through the
// real factory pipeline (DecisionTrackingAndChecksHarness). Tolerance under test:
// |sum - 1| <= max(0.02, 0.005 x count).

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.AuditLog;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

public class ProviderAnswerChecksTests
{
    private static DecisionRequest One(DecisionQuestion question) => new([question]) { State = JsonSerializer.SerializeToElement("text") };

    private static DecisionQuestion Binary() => new BinaryDecisionQuestion("q", "Is it?", "Yes", "No");

    private static DecisionQuestion Choice(params string[] ids) => new ChoiceDecisionQuestion(
        "q",
        ids.Select(k => new DecisionCandidate(k, $"Candidate {k}")).ToList(),
        "Which?");

    private static DecisionQuestion Score(int levels) => new ScoreDecisionQuestion(
        "q",
        Enumerable.Range(0, levels).Select(i => new DecisionScoreLevel($"{i}", $"Level {i}")).ToList(),
        "How much?");

    private static DecisionAnswer ChoiceAnswer(string selected, params (string Id, double Value)[] probabilities)
        => new ChoiceDecisionAnswer("q", selected, probabilities.Select(p => new DecisionProbability(p.Id, p.Value)).ToList());

    private static DecisionAnswer ScoreAnswer(double? score, params (string Id, double Value)[] probabilities)
        => new ScoreDecisionAnswer("q", score, probabilities.Select(p => new DecisionProbability(p.Id, p.Value)).ToList());

    private static async Task<Func<Task<DecisionResponse>>> ArrangeAsync(DecisionQuestion question, DecisionAnswer answer)
    {
        var harness = await DecisionTrackingAndChecksHarness.CreateAsync(new FakeDecisionClient(_ => new DecisionResponse([answer])));
        return () => harness.Client.GetDecisionAsync(One(question));
    }

    /// <summary>A distribution over levels "0".."levels-1", all mass on level 0 except what's left over.</summary>
    private static (string Id, double Value)[] ScoreProbabilities(int levels, double levelZeroMass)
        => Enumerable.Range(0, levels).Select(i => ($"{i}", i == 0 ? levelZeroMass : 0.0)).ToArray();

    #region Happy path

    public class GivenChoiceProbabilitiesRoundedToSumPoint99
    {
        [Fact]
        public async Task Passes()
        {
            var act = await ArrangeAsync(Choice("a", "b", "c"), ChoiceAnswer("a", ("a", 0.33), ("b", 0.33), ("c", 0.33)));

            await Should.NotThrowAsync(act);
        }
    }

    public class GivenATenLevelScoreWithinThePerEntryTolerance
    {
        [Fact]
        public async Task Passes()
        {
            var act = await ArrangeAsync(Score(10), ScoreAnswer(0, ScoreProbabilities(10, levelZeroMass: 0.96)));

            await Should.NotThrowAsync(act);
        }
    }

    public class GivenAScoreWithNoScoreValue
    {
        [Fact]
        public async Task Passes()
        {
            var act = await ArrangeAsync(Score(3), ScoreAnswer(null, ("0", 0.2), ("1", 0.5), ("2", 0.3)));

            await Should.NotThrowAsync(act);
        }
    }

    // An unanswered answer has nothing to range-check, even when the provider still reports a stray confidence.
    public class GivenAnUnansweredAnswerWithAnOutOfRangeConfidence
    {
        [Fact]
        public async Task Passes()
        {
            var unanswered = new UnansweredDecisionAnswer("q", DecisionKind.Binary) { Reason = DecisionUnansweredReason.Refusal };
            unanswered.AdditionalProperties = new AdditionalPropertiesDictionary { ["confidence"] = 7.0 };
            var act = await ArrangeAsync(Binary(), unanswered);

            await Should.NotThrowAsync(act);
        }
    }

    #endregion

    #region Sad path

    // M.E.AI's own constructors reject a probability outside [0, 1] or NaN, so those shapes can't be
    // built here; the checker's range test stays as a guard for answers built another way.
    public class GivenAnInconsistentAnswer
    {
        private static DecisionAnswer WithConfidence(DecisionAnswer answer, double confidence)
        {
            answer.AdditionalProperties = new AdditionalPropertiesDictionary { ["confidence"] = confidence };
            return answer;
        }

        public static TheoryData<string, DecisionQuestion, DecisionAnswer> Cases => new()
        {
            { "choice distribution missing a candidate", Choice("a", "b", "c"), ChoiceAnswer("a", ("a", 0.6), ("b", 0.4)) },
            { "choice that wasn't offered", Choice("a", "b"), ChoiceAnswer("z", ("a", 0.5), ("b", 0.5)) },
            { "choice probabilities summing to 0.8", Choice("a", "b"), ChoiceAnswer("a", ("a", 0.5), ("b", 0.3)) },
            { "score above the top level", Score(3), ScoreAnswer(2.5, ("0", 0.0), ("1", 0.0), ("2", 1.0)) },
            { "score distribution with the wrong ids", Score(3), ScoreAnswer(1.0, ("0", 0.2), ("1", 0.6), ("3", 0.2)) },
            { "confidence below 0", Choice("a", "b"), WithConfidence(ChoiceAnswer("a", ("a", 0.6), ("b", 0.4)), -0.1) },
            { "confidence is NaN", Choice("a", "b"), WithConfidence(ChoiceAnswer("a", ("a", 0.6), ("b", 0.4)), double.NaN) },
            { "ten-level score summing to 0.94, outside the per-entry tolerance", Score(10), ScoreAnswer(0, ScoreProbabilities(10, levelZeroMass: 0.94)) },
        };

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task ThrowsAIProviderException(string _, DecisionQuestion question, DecisionAnswer answer)
        {
            var act = await ArrangeAsync(question, answer);

            await Should.ThrowAsync<AIProviderException>(act);
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task RecordsAFailedCall(string _, DecisionQuestion question, DecisionAnswer answer)
        {
            var harness = await DecisionTrackingAndChecksHarness.CreateAsync(new FakeDecisionClient(_ => new DecisionResponse([answer])));

            await Should.ThrowAsync<AIProviderException>(() => harness.Client.GetDecisionAsync(One(question)));

            harness.AuditLogServiceMock.Verify(
                x => x.QueueRecordAuditLogFailureAsync(
                    It.IsAny<AIAuditLog>(), It.IsAny<AIAuditPrompt?>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }

    /// <summary>DR-14 AC9 — a provider that skips a question in a multi-question batch is recorded as
    /// a failed call, the same as a single-question inconsistent answer.</summary>
    public class GivenATwoQuestionBatchWhereTheProviderSkipsOne
    {
        [Fact]
        public async Task RecordsAFailedCall()
        {
            var request = new DecisionRequest(
            [
                new BinaryDecisionQuestion("a", "Is it?", "Yes", "No"),
                new BinaryDecisionQuestion("b", "Is it also?", "Yes", "No"),
            ])
            {
                State = JsonSerializer.SerializeToElement("text"),
            };

            var harness = await DecisionTrackingAndChecksHarness.CreateAsync(
                new FakeDecisionClient(_ => new DecisionResponse([new BinaryDecisionAnswer("a", 0.5)])));

            await Should.ThrowAsync<AIProviderException>(() => harness.Client.GetDecisionAsync(request));

            harness.AuditLogServiceMock.Verify(
                x => x.QueueRecordAuditLogFailureAsync(
                    It.IsAny<AIAuditLog>(), It.IsAny<AIAuditPrompt?>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }

    #endregion
}
