using System.Text.Json;
using Microsoft.Extensions.AI;

#pragma warning disable UMBRACOAI_DECISION // Implements the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Checks that a provider's <see cref="DecisionResponse"/> actually answers what a
/// <see cref="DecisionRequest"/> asked: exactly one answer per question, in question order, each with
/// the question's id and kind; every probability in range; a choice or score distribution that covers
/// exactly the candidates/levels offered and sums close enough to 1; a choice that is one of the
/// candidates; a score within the levels; and, when present, a confidence in range.
/// </summary>
/// <remarks>
/// <para>
/// Used only by <see cref="AIErrorClassifyingDecisionClient"/>, which calls it inside the tracking
/// middleware so a mismatch is recorded as a tracked/audited failure rather than a false success.
/// </para>
/// <para>
/// An <see cref="UnansweredDecisionAnswer"/> with the right id and kind passes: it has no values to check,
/// and each caller decides what an unanswered question means.
/// </para>
/// </remarks>
internal static class DecisionAnswerChecker
{
    /// <summary>The minimum tolerance a choice/score distribution's sum is allowed to miss 1 by.</summary>
    private const double MinimumSumTolerance = 0.02;

    /// <summary>The extra tolerance added per distribution entry, on top of <see cref="MinimumSumTolerance"/>.</summary>
    private const double PerEntrySumTolerance = 0.005;

    /// <summary>
    /// Checks every question in <paramref name="request"/> was answered, in order, by an answer of its own
    /// kind that holds together, and that <paramref name="response"/> carries no answer for a question that
    /// wasn't asked. Every question's id is assumed already validated non-blank and unique by
    /// <see cref="ValidatingDecisionClient"/>, outside this check.
    /// </summary>
    public static void Check(DecisionRequest request, DecisionResponse response)
    {
        var answers = response.Answers ?? [];
        var questions = request.Questions;

        CheckNoUnaskedAnswers(questions, answers);

        for (var i = 0; i < questions.Count; i++)
        {
            var question = questions[i];
            var answer = i < answers.Count ? answers[i] : null;

            if (answer is null || !string.Equals(answer.QuestionId, question.Id, StringComparison.Ordinal))
            {
                throw answer is not null && answers.Any(a => string.Equals(a?.QuestionId, question.Id, StringComparison.Ordinal))
                    ? AIDecisionExceptionFactory.CreateOutOfOrderAnswerException(question, answer)
                    : AIDecisionExceptionFactory.CreateMissingAnswerException(question);
            }

            if (answer.Kind != question.Kind)
            {
                throw AIDecisionExceptionFactory.CreateKindMismatchException(question, answer);
            }

            CheckAnswer(question, answer);
        }

        // Every question matched its own answer in order, so anything left over answers a question twice.
        if (answers.Count > questions.Count)
        {
            throw AIDecisionExceptionFactory.CreateExtraAnswerException(answers[questions.Count]?.QuestionId ?? "(null)");
        }
    }

    private static void CheckNoUnaskedAnswers(IReadOnlyList<DecisionQuestion> questions, IList<DecisionAnswer> answers)
    {
        var askedIds = questions.Select(q => q.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var answer in answers)
        {
            if (answer is not null && !askedIds.Contains(answer.QuestionId))
            {
                throw AIDecisionExceptionFactory.CreateExtraAnswerException(answer.QuestionId);
            }
        }
    }

    private static void CheckAnswer(DecisionQuestion question, DecisionAnswer answer)
    {
        switch (answer)
        {
            case BinaryDecisionAnswer binary:
                CheckProbability(question, binary.TrueProbability, "true-probability");
                break;
            case ChoiceDecisionAnswer choice when question is ChoiceDecisionQuestion choiceQuestion:
                CheckChoice(choiceQuestion, choice);
                break;
            case ScoreDecisionAnswer score when question is ScoreDecisionQuestion scoreQuestion:
                CheckScore(scoreQuestion, score);
                break;
        }

        CheckConfidence(question, answer);
    }

    private static void CheckChoice(ChoiceDecisionQuestion question, ChoiceDecisionAnswer answer)
    {
        // The selected id is `string` but a provider adapter deserializing JSON can still hand over null.
        if (answer.SelectedCandidateId is null)
        {
            throw AIDecisionExceptionFactory.CreateInvalidAnswerException(question, "a missing candidate");
        }

        var candidateIds = question.Candidates.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);

        CheckDistribution(question, candidateIds, answer.Probabilities);

        if (!candidateIds.Contains(answer.SelectedCandidateId))
        {
            throw AIDecisionExceptionFactory.CreateInvalidAnswerException(
                question, $"an unrecognized candidate '{AIDecisionExceptionFactory.Truncate(answer.SelectedCandidateId)}'");
        }
    }

    private static void CheckScore(ScoreDecisionQuestion question, ScoreDecisionAnswer answer)
    {
        var levelIds = question.Levels.Select(l => l.Id).ToHashSet(StringComparer.Ordinal);

        CheckDistribution(question, levelIds, answer.Probabilities);

        // A null score is allowed: the caller can derive it from the probabilities.
        if (answer.Score is { } score && !(score >= 0 && score <= levelIds.Count - 1))
        {
            throw AIDecisionExceptionFactory.CreateInvalidAnswerException(
                question, $"a score of {score} out of range [0, {levelIds.Count - 1}]");
        }
    }

    /// <summary>
    /// Checks a choice/score distribution covers exactly <paramref name="expectedIds"/> once each, every
    /// value in [0, 1], and the values sum to 1 within <c>max(0.02, 0.005 × count)</c>.
    /// </summary>
    private static void CheckDistribution(
        DecisionQuestion question,
        HashSet<string> expectedIds,
        IReadOnlyList<DecisionProbability>? probabilities)
    {
        if (probabilities is null
            || probabilities.Count != expectedIds.Count
            || !probabilities.Select(p => p.Id).ToHashSet(StringComparer.Ordinal).SetEquals(expectedIds))
        {
            throw AIDecisionExceptionFactory.CreateInvalidAnswerException(
                question, "a probability distribution that doesn't exactly match the question's candidates or levels");
        }

        foreach (var probability in probabilities)
        {
            CheckProbability(question, probability.Value, "probability");
        }

        CheckSum(question, probabilities.Select(p => p.Value).ToList());
    }

    /// <summary>
    /// Checks <paramref name="probability"/> is in [0, 1]. Written as a positive range test, not
    /// <c>probability &lt; 0 || probability &gt; 1</c>, because every comparison against
    /// <see cref="double.NaN"/> evaluates to <see langword="false"/>, which would let a NaN
    /// probability silently pass a negated check.
    /// </summary>
    private static void CheckProbability(DecisionQuestion question, double probability, string label)
    {
        if (!(probability >= 0 && probability <= 1))
        {
            throw AIDecisionExceptionFactory.CreateInvalidAnswerException(
                question, $"a {label} of {probability} outside [0, 1]");
        }
    }

    /// <summary>
    /// Checks <paramref name="values"/> sums to 1 within <c>max(0.02, 0.005 × count)</c>. Written as a
    /// positive range test for the same NaN reason as <see cref="CheckProbability"/>.
    /// </summary>
    private static void CheckSum(DecisionQuestion question, IReadOnlyCollection<double> values)
    {
        var sum = values.Sum();
        var tolerance = Math.Max(MinimumSumTolerance, PerEntrySumTolerance * values.Count);

        if (!(Math.Abs(sum - 1.0) <= tolerance))
        {
            throw AIDecisionExceptionFactory.CreateInvalidAnswerException(
                question, $"probabilities summing to {sum} instead of 1");
        }
    }

    private static void CheckConfidence(DecisionQuestion question, DecisionAnswer answer)
    {
        if (TryGetConfidence(answer) is { } value && !(value >= 0 && value <= 1))
        {
            throw AIDecisionExceptionFactory.CreateInvalidAnswerException(
                question, $"a confidence of {value} outside [0, 1]");
        }
    }

    /// <summary>
    /// Reads the answer's <see cref="AIDecisionAnswerProperties.Confidence"/>, whatever numeric type the
    /// provider stored it as. <see langword="null"/> when absent or not a number.
    /// </summary>
    private static double? TryGetConfidence(DecisionAnswer answer)
    {
        if (answer.AdditionalProperties?.TryGetValue(AIDecisionAnswerProperties.Confidence, out var raw) != true)
        {
            return null;
        }

        return raw switch
        {
            double d => d,
            float f => f,
            decimal m => (double)m,
            int i => i,
            long l => l,
            JsonElement { ValueKind: JsonValueKind.Number } element => element.GetDouble(),
            _ => null,
        };
    }
}
