using Microsoft.Extensions.AI;

using Umbraco.AI.Core.Providers;
using Umbraco.AI.Core.Providers.Errors;

#pragma warning disable UMBRACOAI_DECISION // The decision capability is experimental
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// A decision client decorator that translates provider SDK exceptions into a classified
/// <see cref="AIProviderException"/> using the originating provider's
/// <see cref="IAIProvider.ClassifyError"/>, and rejects a provider's response when it doesn't answer
/// what was asked.
/// </summary>
/// <remarks>
/// Applied innermost by <see cref="AIDecisionClientFactory"/> — around the provider's client
/// and beneath the middleware pipeline, mirroring <c>AIErrorClassifyingSpeechToTextClient</c>.
/// The caller's own cancellation propagates untouched (any other cancellation, such as an HTTP
/// timeout, is classified); an already-classified <see cref="AIProviderException"/> passes through
/// unchanged. Unlike the other <c>AIErrorClassifying*</c> clients it deliberately maps a provider's
/// <see cref="ArgumentException"/> to <see cref="AIProviderErrorCategory.InvalidRequest"/>, because M.E.AI's
/// decision clients report a bad request shape that way.
/// </remarks>
/// <remarks>
/// Unlike <see cref="ValidatingDecisionClient"/>, this class does not sit in front of every provider
/// client — <see cref="AIDecisionClientFactory"/> wraps this innermost and <see cref="ValidatingDecisionClient"/>
/// outermost, so a caller error (an invalid <see cref="DecisionRequest"/>) never reaches here to be
/// misreported as a provider failure.
/// </remarks>
/// <remarks>
/// Also rejects a provider's answer that doesn't actually answer what was asked — see
/// <see cref="DecisionAnswerChecker"/> for the full rule set (missing/extra/reordered answers, the wrong
/// answer kind, out-of-range or incomplete probability distributions, an unrecognized choice, an out-of-range
/// score or confidence) — as a classified <see cref="AIProviderException"/>: a provider bug, not a
/// caller error. This has to happen here rather than up in <see cref="AIDecisionService"/>:
/// <see cref="AIDecisionClientFactory"/> wraps this class *inside* the tracking middleware, so throwing
/// from here (instead of after the whole pipeline returns) means <see cref="Observability.IAIOperationTracker"/>
/// sees the failure and records it as such, rather than recording success and only then having the
/// caller told otherwise (see the <c>provider-contract-checks-inside-tracking</c> memory entry).
/// </remarks>
internal sealed class AIErrorClassifyingDecisionClient : DelegatingDecisionClient
{
    private readonly IAIProvider _provider;

    public AIErrorClassifyingDecisionClient(IDecisionClient innerClient, IAIProvider provider)
        : base(innerClient ?? throw new ArgumentNullException(nameof(innerClient)))
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    /// <inheritdoc />
    public override async Task<DecisionResponse> GetDecisionAsync(
        DecisionRequest request,
        DecisionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        DecisionResponse response;
        try
        {
            response = await base.GetDecisionAsync(request, options, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (AIProviderException)
        {
            throw;
        }
        catch (NotSupportedException ex) when (CarriesNonTextContent(request))
        {
            // A provider that can't take non-text input (e.g. images in Contents) says so with
            // NotSupportedException; its message is already written for the caller. Any other
            // NotSupportedException is a provider fault and goes through normal classification.
            throw new AIProviderException(
                new AIProviderErrorInfo(AIProviderErrorCategory.InvalidRequest, ex.Message, null, ex.Message),
                ex);
        }
        catch (ArgumentException ex)
        {
            // Our own request validation runs outside this client (ValidatingDecisionClient), so an
            // ArgumentException here is the provider's SDK rejecting the request (e.g. M.E.AI's OpenAI client
            // when a request has neither state nor contents). It's a caller-fixable error whose message is
            // written for the caller, so keep it as the detail.
            throw new AIProviderException(
                new AIProviderErrorInfo(AIProviderErrorCategory.InvalidRequest, ex.Message, null, ex.Message),
                ex);
        }
        catch (Exception ex)
        {
            throw Classify(ex);
        }

        DecisionAnswerChecker.Check(request, response);

        return response;
    }

    private static bool CarriesNonTextContent(DecisionRequest request)
        => request.Contents.Count > 0
            || request.Questions.Any(q => HasNonText(q.Instructions)
                || q switch
                {
                    BinaryDecisionQuestion b => HasNonText(b.TrueDescription) || HasNonText(b.FalseDescription),
                    ChoiceDecisionQuestion c => c.Candidates.Any(x => HasNonText(x.Description)),
                    ScoreDecisionQuestion sc => sc.Levels.Any(x => HasNonText(x.Description)),
                    _ => false,
                });

    private static bool HasNonText(IEnumerable<AIContent>? parts) => parts?.Any(p => p is not TextContent) == true;

    private AIProviderException Classify(Exception ex) => new(_provider.ClassifyError(ex), ex);
}
