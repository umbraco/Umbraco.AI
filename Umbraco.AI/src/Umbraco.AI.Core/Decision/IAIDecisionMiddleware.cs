using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.AI;

#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Defines middleware that can be applied to AI decision clients.
/// Middleware can implement cross-cutting concerns like tracking, telemetry, caching, etc.
/// </summary>
/// <remarks>
/// The order of middleware execution is controlled by the <see cref="AIDecisionMiddlewareCollectionBuilder"/>
/// using <c>Append</c>, <c>InsertBefore</c>, and <c>InsertAfter</c> methods.
/// </remarks>
[Experimental(AIDecisionDiagnostics.DiagnosticId)]
public interface IAIDecisionMiddleware
{
    /// <summary>
    /// Applies this middleware to the given decision client.
    /// </summary>
    /// <param name="client">The decision client to wrap with middleware.</param>
    /// <returns>The wrapped decision client with middleware applied.</returns>
    IDecisionClient Apply(IDecisionClient client);
}
