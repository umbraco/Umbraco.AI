using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.Automate.Core.Actions;

#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Automate.Helpers;

/// <summary>
/// Maps the Decision actions' saved settings onto M.E.AI's decision types, and an answer back to
/// the values the actions output. Shared so the four actions agree on the details.
/// </summary>
internal static class DecisionActionMapping
{
    /// <summary>
    /// Wraps the settings' text as the request's shared state, a JSON string. <see langword="null"/>
    /// when there is none.
    /// </summary>
    public static JsonElement? ToState(string? context)
        => string.IsNullOrEmpty(context) ? null : JsonSerializer.SerializeToElement(context);

    /// <summary>
    /// Maps key/value rows to candidates, in order, trimming each. A blank value is described by the
    /// key, as M.E.AI needs a description. A null row or key maps to an empty id, which M.E.AI rejects
    /// with an <see cref="ArgumentException"/> the actions report as a validation error.
    /// </summary>
    public static List<DecisionCandidate> ToCandidates(IReadOnlyList<Actions.AskChoiceDecisionOption>? options)
    {
        var candidates = new List<DecisionCandidate>(options?.Count ?? 0);
        foreach (var option in options ?? [])
        {
            var key = option?.Key?.Trim() ?? string.Empty;
            var value = option?.Value?.Trim();
            candidates.Add(new DecisionCandidate(key, string.IsNullOrEmpty(value) ? key : value));
        }

        return candidates;
    }

    /// <summary>
    /// Maps level labels, lowest first, to levels with positional ids ("0", "1", ...), so two levels
    /// with the same wording stay apart.
    /// </summary>
    public static List<DecisionScoreLevel> ToLevels(IReadOnlyList<string>? labels)
    {
        var levels = new List<DecisionScoreLevel>(labels?.Count ?? 0);
        for (var i = 0; i < (labels?.Count ?? 0); i++)
        {
            levels.Add(new DecisionScoreLevel(i.ToString(System.Globalization.CultureInfo.InvariantCulture), labels![i] ?? string.Empty));
        }

        return levels;
    }

    /// <summary>
    /// The answer's score, or the expected score derived from its probabilities when the provider
    /// gives only those.
    /// </summary>
    public static double ScoreOf(ScoreDecisionAnswer answer, ScoreDecisionQuestion question)
        => answer.Score ?? answer.GetExpectedScore(question)
            ?? throw new InvalidOperationException("The AI provider's score answer has no score and no probabilities to derive one from.");

    /// <summary>
    /// The label of the level nearest to <paramref name="score"/>: the position rounded to the
    /// nearest whole index (midpoints away from zero), clamped to a valid position.
    /// </summary>
    public static string NearestLevelLabel(IReadOnlyList<string>? labels, double score)
    {
        if (labels is null || labels.Count == 0)
        {
            return string.Empty;
        }

        var index = Math.Clamp((int)Math.Round(score, MidpointRounding.AwayFromZero), 0, labels.Count - 1);
        return labels[index] ?? string.Empty;
    }

    /// <summary>
    /// The validation failure for a single-question action whose question went unanswered, naming
    /// the question and the reason.
    /// </summary>
    public static ActionResult UnansweredFailure(string question, UnansweredDecisionAnswer answer)
        => ActionResult.Failed(
            new InvalidOperationException(
                $"The AI could not answer \"{question}\" (reason: {answer.Reason?.ToString().ToLowerInvariant() ?? "unknown"})."),
            StepRunErrorCategory.Validation);
}
