using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

using Microsoft.Extensions.AI;

#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Well-known keys in a <see cref="Microsoft.Extensions.AI.DecisionAnswer.AdditionalProperties"/> bag.
/// </summary>
[Experimental(AIDecisionDiagnostics.DiagnosticId)]
public static class AIDecisionAnswerProperties
{
    /// <summary>
    /// The provider's own confidence summary for an answer, a <see cref="double"/> from 0.0 to 1.0, when
    /// it reports one. Not comparable across providers.
    /// </summary>
    public const string Confidence = "confidence";

    /// <summary>
    /// Reads <see cref="Confidence"/> from <paramref name="answer"/>, whatever numeric type the provider
    /// stored it as. <see langword="null"/> when absent or not a number.
    /// </summary>
    /// <remarks>Used by Umbraco.AI.Automate via InternalsVisibleTo, so renaming or changing it breaks an installed Automate at runtime.</remarks>
    internal static double? ReadConfidence(DecisionAnswer answer)
    {
        if (answer.AdditionalProperties?.TryGetValue(Confidence, out var raw) != true)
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
