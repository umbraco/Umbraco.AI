using System.Diagnostics;

using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.Core.Tools;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Works out, when a chat is read, what a person is shown for each tool call that is waiting for them.
/// </summary>
internal static class AIWaitingApprovalPrompts
{
    /// <summary>How long one read spends on this, over all its waiting calls.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    /// <summary>How many lookups may run at once, counting those that were given up on.</summary>
    public const int MaxRunningLookups = 16;

    /// <summary>The slots every read in the process shares. A lookup holds one until it really ends.</summary>
    public static readonly SemaphoreSlim SharedLookups = new(MaxRunningLookups);

    /// <summary>
    /// The prompts for the calls in <paramref name="messages"/> that wait for <paramref name="userKey"/>. A call
    /// whose prompt could not be worked out has none. Must run in that person's own request: a tool looks things
    /// up to describe a call. Nothing is looked up when nothing waits for them, once <paramref name="timeout"/>
    /// is spent, or while <paramref name="lookups"/> has no free slot.
    /// </summary>
    public static async Task<IReadOnlyDictionary<AIToolApproval, AIToolApprovalPrompt>> ResolveAsync(
        IReadOnlyList<AIMessage> messages,
        Guid userKey,
        AIToolCollection tools,
        ILogger logger,
        TimeSpan timeout,
        SemaphoreSlim lookups,
        CancellationToken cancellationToken)
    {
        var prompts = new Dictionary<AIToolApproval, AIToolApprovalPrompt>();
        var elapsed = Stopwatch.StartNew();

        foreach (var approval in messages.SelectMany(m => m.ToolApprovals))
        {
            if (approval.Status != AIToolApprovalStatus.Waiting || approval.UserKey != userKey || approval.Call is not { } call)
            {
                continue;
            }

            var left = timeout - elapsed.Elapsed;
            if (left <= TimeSpan.Zero)
            {
                break;
            }

            Task<(AIToolApprovalPrompt? Prompt, Type? Failure)>? lookup = null;

            // Only the type of a failure is logged: its message can quote the arguments.
            try
            {
                if (tools.GetById(call.Name) is not { } tool)
                {
                    logger.LogWarning("Tool '{ToolName}' is gone, so waiting call {CallId} can't be shown.", call.Name, call.CallId);
                    continue;
                }

                // A lookup can't be cancelled, so the slots are what stops hung ones piling up.
                if (!lookups.Wait(0, CancellationToken.None))
                {
                    logger.LogWarning(
                        "Too many tool lookups are still running, so waiting call {CallId} of '{ToolName}' can't be shown.",
                        call.CallId,
                        call.Name);
                    continue;
                }

                // On another thread, so that a tool that blocks can be given up on too. Run with no token: the
                // slot is released by the continuation, when the tool itself is done. A call stored without
                // arguments runs with none, so it is described that way too.
                lookup = Task.Run(
                    () => AIToolApprovalPrompt.TryBuildAsync(tool, call.Arguments ?? new Dictionary<string, object?>()),
                    CancellationToken.None);
                _ = lookup.ContinueWith(
                    t =>
                    {
                        _ = t.Exception; // Observed here, as nobody may be waiting any more.
                        lookups.Release();
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);

                var (prompt, failure) = await lookup.WaitAsync(left, cancellationToken);
                if (prompt is not null)
                {
                    prompts[approval] = prompt;
                }
                else
                {
                    LogFailure(failure!.Name);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogFailure(ex.GetType().Name);

                // Still running means the time is spent. The clock alone can read a hair short of it.
                if (lookup is { IsCompleted: false })
                {
                    break;
                }
            }

            void LogFailure(string failure)
                => logger.LogWarning(
                    "Tool '{ToolName}' could not describe waiting call {CallId}: {Failure}.", call.Name, call.CallId, failure);
        }

        return prompts;
    }
}
