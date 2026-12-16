#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using Microsoft.Extensions.AI;

namespace Umbraco.AI.Tests.Common.Fakes;

/// <summary>
/// Fake implementation of <see cref="IDecisionClient"/> for use in tests.
/// </summary>
public class FakeDecisionClient : IDecisionClient
{
    private readonly Func<DecisionRequest, DecisionResponse> _respond;

    public FakeDecisionClient(Func<DecisionRequest, DecisionResponse>? respond = null)
    {
        _respond = respond ?? (request => new DecisionResponse(
            request.Questions
                .Select(q => (DecisionAnswer)new BinaryDecisionAnswer(q.Id, 0.9))
                .ToList()));
    }

    /// <summary>
    /// Gets the list of (request, options) pairs that were passed to <see cref="GetDecisionAsync"/>.
    /// A call is recorded before the response function runs, so one that throws is still recorded.
    /// </summary>
    public List<(DecisionRequest Request, DecisionOptions? Options)> ReceivedRequests { get; } = [];

    public Task<DecisionResponse> GetDecisionAsync(
        DecisionRequest request,
        DecisionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ReceivedRequests.Add((request, options));
        return Task.FromResult(_respond(request));
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        if (serviceKey is null && serviceType.IsInstanceOfType(this))
        {
            return this;
        }

        return null;
    }

    public void Dispose()
    {
        // Nothing to dispose
    }
}
