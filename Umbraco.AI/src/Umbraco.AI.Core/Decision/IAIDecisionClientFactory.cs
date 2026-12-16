using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Profiles;

#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Factory for creating configured IDecisionClient instances.
/// Handles client creation from providers and middleware application.
/// </summary>
[Experimental(AIDecisionDiagnostics.DiagnosticId)]
public interface IAIDecisionClientFactory
{
    /// <summary>
    /// Creates a fully configured decision client for the given profile.
    /// </summary>
    /// <param name="profile">The AI profile containing model and connection information.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A configured IDecisionClient with all middleware applied.</returns>
    Task<IDecisionClient> CreateClientAsync(
        AIProfile profile,
        CancellationToken cancellationToken = default);
}
