using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Providers.Errors;

#pragma warning disable UMBRACOAI_DECISION // Implements the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Builds the <see cref="AIProviderException"/>s thrown when a provider's answer doesn't match what a
/// question asked for.
/// </summary>
/// <remarks>
/// Used by <see cref="DecisionAnswerChecker"/> through <see cref="AIErrorClassifyingDecisionClient"/>,
/// inside the tracking middleware, so the failure is recorded rather than seen as a success.
/// </remarks>
internal static class AIDecisionExceptionFactory
{
    internal static AIProviderException CreateKindMismatchException(DecisionQuestion question, DecisionAnswer actualAnswer)
    {
        var expected = KindName(question.Kind);
        var actual = KindName(actualAnswer.Kind);
        return new(new AIProviderErrorInfo(
            AIProviderErrorCategory.Unknown,
            $"The AI provider answered question '{Truncate(question.Id)}' with a {actual} answer, but it expected a {expected} answer.",
            ProviderCode: null,
            RawMessage: $"Question '{Truncate(question.Id)}' expected a {expected} answer but received a {actual} answer ('{actualAnswer.GetType().FullName}')."));
    }

    internal static AIProviderException CreateMissingAnswerException(DecisionQuestion question) =>
        new(new AIProviderErrorInfo(
            AIProviderErrorCategory.Unknown,
            $"The AI provider did not answer question '{Truncate(question.Id)}'.",
            ProviderCode: null,
            RawMessage: $"No answer was returned for question id '{Truncate(question.Id)}'."));

    internal static AIProviderException CreateOutOfOrderAnswerException(DecisionQuestion question, DecisionAnswer actualAnswer) =>
        new(new AIProviderErrorInfo(
            AIProviderErrorCategory.Unknown,
            $"The AI provider answered the questions out of order: expected the answer to '{Truncate(question.Id)}' here, but got the answer to '{Truncate(actualAnswer.QuestionId)}'.",
            ProviderCode: null,
            RawMessage: $"Answers must follow question order. Expected question id '{Truncate(question.Id)}', received '{Truncate(actualAnswer.QuestionId)}'."));

    internal static AIProviderException CreateExtraAnswerException(string answerId)
    {
        var truncatedId = Truncate(answerId);
        return new(new AIProviderErrorInfo(
            AIProviderErrorCategory.Unknown,
            $"The AI provider answered question '{truncatedId}', which wasn't asked.",
            ProviderCode: null,
            RawMessage: $"Received an answer keyed '{truncatedId}', which is not among the request's question ids."));
    }

    /// <summary>
    /// Builds the exception for every inconsistency <see cref="DecisionAnswerChecker"/> finds within an
    /// otherwise correctly-shaped answer (an out-of-range probability, an incomplete distribution, an
    /// unrecognized choice, a distribution that doesn't sum to 1, an out-of-range score or confidence).
    /// One shared method, rather than one per rule, since every one of those is the same shape of
    /// problem — an answer that doesn't hold together — and <paramref name="reason"/> already carries
    /// what makes this one specific.
    /// </summary>
    /// <param name="question">The question whose answer is invalid.</param>
    /// <param name="reason">A plain-English description of what's wrong with the answer.</param>
    internal static AIProviderException CreateInvalidAnswerException(DecisionQuestion question, string reason) =>
        new(new AIProviderErrorInfo(
            AIProviderErrorCategory.Unknown,
            $"The AI provider answered question '{Truncate(question.Id)}' with {reason}.",
            ProviderCode: null,
            RawMessage: $"Question '{Truncate(question.Id)}': {reason}."));

    /// <summary>The lower-case name of <paramref name="kind"/> used in messages, audit data and tags, e.g. <c>"binary"</c>.</summary>
    internal static string KindName(DecisionKind kind) => kind.ToString().ToLowerInvariant();

    /// <summary>
    /// Truncates a provider-supplied string (an answer id or a free-text choice) to
    /// <paramref name="maxLength"/> characters, with an ellipsis, before it goes into an exception
    /// message — a misbehaving provider's "answer" could otherwise be arbitrarily large. Null-safe
    /// (renders as <c>"(null)"</c>) since a provider-supplied value isn't guaranteed non-null even where
    /// its declared type says <see langword="required"/> — <c>required</c> is a compile-time guarantee,
    /// not one JSON deserialization enforces.
    /// </summary>
    internal static string Truncate(string? value, int maxLength = 100)
    {
        if (value is null)
        {
            return "(null)";
        }

        return value.Length <= maxLength ? value : value[..maxLength] + "...";
    }
}
