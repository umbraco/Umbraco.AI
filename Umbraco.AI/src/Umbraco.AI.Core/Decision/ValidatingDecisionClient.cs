using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.AI;

#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// A decision client decorator that validates a <see cref="DecisionRequest"/> before it is
/// allowed to reach any inner <see cref="IDecisionClient"/>.
/// </summary>
/// <remarks>
/// Applied in front of every provider's <see cref="IDecisionClient"/>. A caller error (an empty batch,
/// duplicate/blank question ids, blank instructions, a <see cref="ChoiceDecisionQuestion"/> with too
/// few/too many candidates, a <see cref="ScoreDecisionQuestion"/> with too few/too many levels) is
/// rejected here, before any provider SDK call is made.
/// </remarks>
[Experimental(AIDecisionDiagnostics.DiagnosticId)]
internal sealed class ValidatingDecisionClient(IDecisionClient innerClient) : DelegatingDecisionClient(innerClient)
{
    /// <inheritdoc />
    public override Task<DecisionResponse> GetDecisionAsync(
        DecisionRequest request,
        DecisionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Validate(request);

        return base.GetDecisionAsync(request, options, cancellationToken);
    }

    private static void Validate(DecisionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var error = DecisionQuestionValidator.ValidateRequest(request);
        if (error is not null)
        {
            throw new ArgumentException(error, nameof(request));
        }
    }
}
