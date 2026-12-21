using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Providers.Errors;

#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Defines an AI decision service that resolves a Decision profile and answers a
/// <see cref="DecisionRequest"/> through it. This service acts as a thin layer over
/// <see cref="IAIDecisionClientFactory"/>, adding Umbraco-specific profile/connection resolution.
/// Mirrors <see cref="Umbraco.AI.Core.Chat.IAIChatService"/>: a builder-based surface only, with the
/// builder carrying the profile (by id or alias), the alias and any per-call options.
/// </summary>
/// <remarks>
/// Typed answers come from M.E.AI's own <c>DecisionDefinition&lt;T&gt;</c> over a client from
/// <see cref="CreateDecisionClientAsync"/>.
/// </remarks>
[Experimental(AIDecisionDiagnostics.DiagnosticId)]
public interface IAIDecisionService
{
    /// <summary>
    /// Asks every question in <paramref name="request"/> using an inline decision builder, with full
    /// observability (notifications, telemetry, duration tracking).
    /// </summary>
    /// <param name="configure">Action to configure the inline decision via the builder.</param>
    /// <param name="request">The shared state, contents and questions to ask.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>The decision response, with one answer per question, in question order.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="request"/> is shaped incorrectly (e.g. no questions, duplicate or blank question
    /// ids, or a question shaped incorrectly for its kind). Rejected before any provider is reached; see
    /// <see cref="ValidatingDecisionClient"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Decision is turned off, no profile matches the builder's configured profile ID/alias (or none was
    /// configured and no default Decision profile exists), the resolved profile isn't a Decision profile,
    /// or a subscriber cancelled the execution via <see cref="AIDecisionExecutingNotification"/>.
    /// </exception>
    /// <exception cref="AIProviderException">
    /// The provider's answers don't match what was asked, or the provider failed. A provider bug or
    /// outage, not a caller error.
    /// </exception>
    Task<DecisionResponse> GetDecisionAsync(
        Action<AIDecisionBuilder> configure,
        DecisionRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a decision client for a profile, with Umbraco AI's wrappers applied and the runtime
    /// context scoped per call.
    /// </summary>
    /// <remarks>
    /// Calling the returned client does not publish <see cref="AIDecisionExecutingNotification"/> or
    /// <see cref="AIDecisionExecutedNotification"/>. Use <see cref="GetDecisionAsync"/> for those.
    /// Options set on the builder with <see cref="AIDecisionBuilder.WithDecisionOptions"/> apply to
    /// any call that passes none of its own.
    /// </remarks>
    /// <param name="configure">Action to configure the inline decision via the builder.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>A configured <see cref="IDecisionClient"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// Decision is turned off, no profile matches the builder's configured profile ID/alias (or none was
    /// configured and no default Decision profile exists), or the resolved profile isn't a Decision profile.
    /// </exception>
    Task<IDecisionClient> CreateDecisionClientAsync(
        Action<AIDecisionBuilder> configure,
        CancellationToken cancellationToken = default);
}
