#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Well-known keys in a <see cref="Microsoft.Extensions.AI.DecisionAnswer.AdditionalProperties"/> bag.
/// </summary>
public static class AIDecisionAnswerProperties
{
    /// <summary>
    /// The provider's own confidence summary for an answer, a <see cref="double"/> from 0.0 to 1.0, when
    /// it reports one. Not comparable across providers.
    /// </summary>
    public const string Confidence = "confidence";
}
