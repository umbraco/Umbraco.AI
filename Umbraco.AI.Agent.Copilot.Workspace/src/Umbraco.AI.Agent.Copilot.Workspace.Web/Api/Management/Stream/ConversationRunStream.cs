using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Lifecycle;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Api.Management.Stream;

/// <summary>
/// Streams a run while holding its conversation's run lock.
/// </summary>
internal static class ConversationRunStream
{
    private const string LockLostMessage = "This reply was stopped because it lost its turn in the conversation.";

    /// <summary>
    /// Passes <paramref name="events"/> on, keeping the run's lock until the stream ends, fails or is
    /// abandoned. The closing event is held back until the run is stored and the lock is free, so the client's
    /// next request, sent as soon as it sees it, is neither refused nor run on stale state.
    /// <paramref name="closingKnown"/> gets that event before the lock is freed, when the run kept the lock.
    /// </summary>
    public static async IAsyncEnumerable<IAGUIEvent> HoldAsync(
        AIConversationRun run,
        IAsyncEnumerable<IAGUIEvent> events,
        [EnumeratorCancellation] CancellationToken cancellationToken = default,
        Action<IAGUIEvent>? closingKnown = null)
    {
        IAGUIEvent? closing = null;
        ExceptionDispatchInfo? failure = null;
        var lost = false;

        try
        {
            await using var heartbeat = run.KeepAlive();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, heartbeat.Lost);
            await using var enumerator = events.GetAsyncEnumerator(stop.Token);
            while (true)
            {
                try
                {
                    if (!await enumerator.MoveNextAsync())
                    {
                        break;
                    }
                }
                catch (OperationCanceledException) when (heartbeat.Lost.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
                {
                    lost = true;
                    break;
                }
                catch (Exception ex) when (closing is not null)
                {
                    // Thrown after the reply finished: the client still gets its closing event first.
                    failure = ExceptionDispatchInfo.Capture(ex);
                    break;
                }

                if (enumerator.Current is RunFinishedEvent or RunErrorEvent)
                {
                    closing = enumerator.Current;
                }
                else
                {
                    yield return enumerator.Current;
                }
            }
        }
        finally
        {
            if (!lost && closing is not null)
            {
                closingKnown?.Invoke(closing);
            }

            await run.ReleaseAsync();
        }

        if (lost)
        {
            yield return new RunErrorEvent
            {
                Message = LockLostMessage,
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            };
        }
        else if (closing is not null)
        {
            yield return closing;
        }

        failure?.Throw();
    }
}
