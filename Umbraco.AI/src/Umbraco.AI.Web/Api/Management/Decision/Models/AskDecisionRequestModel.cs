using System.Text.Json.Serialization;

namespace Umbraco.AI.Web.Api.Management.Decision.Models;

/// <summary>
/// Request model for asking a Decision question.
/// </summary>
public class AskDecisionRequestModel
{
    /// <summary>
    /// Optional profile ID or alias to use. If omitted, the default Decision profile is used.
    /// </summary>
    public string? ProfileIdOrAlias { get; init; }

    /// <summary>
    /// The plain text being judged by <see cref="Question"/>, when there is any. Sent as a JSON string,
    /// mirroring <c>Microsoft.Extensions.AI.DecisionRequest.State</c>.
    /// </summary>
    public string? State { get; init; }

    /// <summary>
    /// The question to ask.
    /// </summary>
    public required DecisionQuestionModel Question { get; init; }
}

/// <summary>
/// Base class for a polymorphic Decision question, discriminated by <c>$type</c>.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(BinaryDecisionQuestionModel), "binary")]
[JsonDerivedType(typeof(ChoiceDecisionQuestionModel), "choice")]
[JsonDerivedType(typeof(ScoreDecisionQuestionModel), "score")]
public abstract class DecisionQuestionModel
{
    /// <summary>
    /// What to decide — the natural-language instructions given to the model.
    /// </summary>
    public required string Instructions { get; init; }
}

/// <summary>
/// A yes/no Decision question.
/// </summary>
public sealed class BinaryDecisionQuestionModel : DecisionQuestionModel
{
    /// <summary>
    /// What "yes" means, when it needs spelling out beyond <see cref="DecisionQuestionModel.Instructions"/>.
    /// </summary>
    public string? TrueDescription { get; init; }

    /// <summary>
    /// What "no" means, when it needs spelling out beyond <see cref="DecisionQuestionModel.Instructions"/>.
    /// </summary>
    public string? FalseDescription { get; init; }
}

/// <summary>
/// A Decision question answered by selecting one of a fixed set of candidates.
/// </summary>
public sealed class ChoiceDecisionQuestionModel : DecisionQuestionModel
{
    /// <summary>
    /// The candidates to choose from. Must contain between 2 and 255 entries with unique, non-blank ids.
    /// </summary>
    public required IReadOnlyList<DecisionCandidateModel> Candidates { get; init; }
}

/// <summary>
/// A Decision question answered with a numeric score against labelled levels.
/// </summary>
public sealed class ScoreDecisionQuestionModel : DecisionQuestionModel
{
    /// <summary>
    /// The score's levels, lowest first. Must contain between 2 and 10 entries with non-blank descriptions.
    /// </summary>
    public required IReadOnlyList<DecisionScoreLevelModel> Levels { get; init; }
}

/// <summary>
/// One selectable candidate of a <see cref="ChoiceDecisionQuestionModel"/>.
/// </summary>
public sealed class DecisionCandidateModel
{
    /// <summary>
    /// The stable identifier returned as the choice response's <c>selectedCandidateId</c> when selected.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// An optional, human-readable elaboration of what <see cref="Id"/> means. The id is used when omitted.
    /// </summary>
    public string? Description { get; init; }
}

/// <summary>
/// One labelled level of a <see cref="ScoreDecisionQuestionModel"/>, lowest first.
/// </summary>
public sealed class DecisionScoreLevelModel
{
    /// <summary>
    /// The level's identifier, used to key the response's <c>probabilities</c>. Defaults to the level's
    /// position (<c>"0"</c>, <c>"1"</c>, ...) when omitted.
    /// </summary>
    public string? Id { get; init; }

    /// <summary>
    /// The level's label, e.g. <c>"poor"</c>, <c>"ok"</c>, <c>"good"</c>.
    /// </summary>
    public required string Description { get; init; }
}
