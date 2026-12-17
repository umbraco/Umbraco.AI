using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.AI;

#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Structural validation for a <see cref="DecisionRequest"/>, shared between
/// <see cref="ValidatingDecisionClient"/> (the last line of defence for any C# caller) and the
/// Management API's <c>AskDecisionController</c> (front-line validation that must run before profile
/// resolution and any provider call). A single set of rules means the two call sites can never drift.
/// M.E.AI doesn't enforce these limits and some providers do, so they stay ours.
/// </summary>
[Experimental(AIDecisionDiagnostics.DiagnosticId)]
internal static class DecisionQuestionValidator
{
    private const int MinChoiceCandidates = 2;
    private const int MaxChoiceCandidates = 255;
    private const int MinScoreLevels = 2;
    private const int MaxScoreLevels = 10;

    /// <summary>
    /// Validates <paramref name="request"/>'s batch shape and every one of its questions.
    /// </summary>
    /// <param name="request">The request to validate.</param>
    /// <returns>
    /// A description of the first rule <paramref name="request"/> breaks, or <see langword="null"/>
    /// when it's valid.
    /// </returns>
    public static string? ValidateRequest(DecisionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Questions is null || request.Questions.Count == 0)
        {
            return "Questions must contain at least one entry.";
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var question in request.Questions)
        {
            if (question is null)
            {
                return "Questions must not contain null entries.";
            }

            if (string.IsNullOrWhiteSpace(question.Id))
            {
                return "Every question's Id must be non-blank.";
            }

            if (!seenIds.Add(question.Id))
            {
                return $"Duplicate question id '{question.Id}'.";
            }
        }

        foreach (var question in request.Questions)
        {
            var error = ValidateQuestion(question);
            if (error is not null)
            {
                return error;
            }
        }

        return null;
    }

    /// <summary>
    /// Validates <paramref name="question"/> against its kind's structural rules.
    /// </summary>
    /// <param name="question">The question to validate.</param>
    /// <returns>
    /// A description of the first rule <paramref name="question"/> breaks, or <see langword="null"/>
    /// when it's valid.
    /// </returns>
    public static string? ValidateQuestion(DecisionQuestion question)
    {
        ArgumentNullException.ThrowIfNull(question);

        if (IsBlank(question.Instructions))
        {
            return "Instructions must not be empty or whitespace.";
        }

        return question switch
        {
            ChoiceDecisionQuestion choiceQuestion => ValidateChoice(choiceQuestion),
            ScoreDecisionQuestion scoreQuestion => ValidateScore(scoreQuestion),
            _ => null
        };
    }

    /// <summary>
    /// Whether <paramref name="contents"/> holds nothing to read: no items, or only whitespace text.
    /// </summary>
    internal static bool IsBlank(IList<AIContent>? contents)
        => contents is null
           || contents.All(c => c is null || (c is TextContent text && string.IsNullOrWhiteSpace(text.Text)));

    private static string? ValidateChoice(ChoiceDecisionQuestion question)
    {
        if (question.Candidates is null || question.Candidates.Count is < MinChoiceCandidates or > MaxChoiceCandidates)
        {
            return $"Candidates must contain between {MinChoiceCandidates} and {MaxChoiceCandidates} entries.";
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in question.Candidates)
        {
            if (candidate is null)
            {
                return "Candidates must not contain null entries.";
            }

            if (string.IsNullOrWhiteSpace(candidate.Id))
            {
                return "Candidate ids must not be empty or whitespace.";
            }

            if (!seenIds.Add(candidate.Id))
            {
                return $"Duplicate candidate id '{candidate.Id}'.";
            }
        }

        return null;
    }

    private static string? ValidateScore(ScoreDecisionQuestion question)
    {
        if (question.Levels is null || question.Levels.Count is < MinScoreLevels or > MaxScoreLevels)
        {
            return $"Levels must contain between {MinScoreLevels} and {MaxScoreLevels} entries.";
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var level in question.Levels)
        {
            if (level is null)
            {
                return "Levels must not contain null entries.";
            }

            if (string.IsNullOrWhiteSpace(level.Id))
            {
                return "Level ids must not be empty or whitespace.";
            }

            if (!seenIds.Add(level.Id))
            {
                return $"Duplicate level id '{level.Id}'.";
            }

            if (IsBlank(level.Description))
            {
                return "Levels must not contain empty or whitespace descriptions.";
            }
        }

        return null;
    }
}
