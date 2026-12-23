using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Events.Special;
using Umbraco.AI.AGUI.Events.Tools;
using Umbraco.AI.AGUI.Streaming;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Shows a reply to the other members watching its chat, while the sender's own stream passes through as it is.
/// Nothing here waits for a watcher or fails the run.
/// </summary>
public sealed class CopilotWorkspaceRunRelay
{
    internal const string RunStartedMethod = "runStarted";
    internal const string AGUIEventMethod = "aguiEvent";
    internal const string RunFinishedMethod = "runFinished";

    private const int LifecycleBytes = 256;

    private readonly CopilotWorkspaceHubBroadcaster _broadcaster;
    private readonly AIMemoryTextRedactor _redactor;
    private readonly IUserService _userService;
    private readonly ILogger<CopilotWorkspaceRunRelay> _logger;

    internal CopilotWorkspaceRunRelay(
        CopilotWorkspaceHubBroadcaster broadcaster,
        AIMemoryTextRedactor redactor,
        IUserService userService,
        ILogger<CopilotWorkspaceRunRelay> logger)
    {
        _broadcaster = broadcaster;
        _redactor = redactor;
        _userService = userService;
        _logger = logger;
    }

    /// <summary>
    /// Passes <paramref name="events"/> on unchanged, sending other members <c>runStarted</c>, a safe copy of
    /// each event, and <c>runFinished</c> once, however the stream ends. A stream nobody reads sends nothing.
    /// </summary>
    /// <param name="conversationId">The chat.</param>
    /// <param name="senderUserKey">Whose run it is; their own connections get nothing.</param>
    /// <param name="events">The run's events, which must end only after the run is saved and its lock is free.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    internal async IAsyncEnumerable<IAGUIEvent> RelayAsync(
        Guid conversationId,
        Guid senderUserKey,
        IAsyncEnumerable<IAGUIEvent> events,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var runId = Guid.NewGuid().ToString();
        var live = new CopilotWorkspaceLiveRun(runId);
        var state = new RelayState();
        var finished = false;

        // Looked up when a send first needs it, never on the sender's stream.
        var senderName = new Lazy<Task<string>>(() => GetSenderNameAsync(senderUserKey));

        SendRunStarted(conversationId, runId, senderUserKey, senderName);

        try
        {
            await foreach (var evt in events.WithCancellation(cancellationToken))
            {
                finished |= evt is RunFinishedEvent;
                SendApprovalsWaiting(conversationId, runId, senderUserKey, senderName, evt, state);
                SendEvent(conversationId, runId, senderUserKey, live, evt, state);
                yield return evt;
            }
        }
        finally
        {
            // Runs after the events are disposed, so the lock is free here too.
            SendRunFinished(conversationId, runId, senderUserKey, failed: !finished);
        }
    }

    // Never fails: a name that can't be read must not cost anyone the message it goes in.
    private async Task<string> GetSenderNameAsync(Guid senderUserKey)
    {
        try
        {
            return (await _userService.GetAsync(senderUserKey))?.Name ?? string.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't read the name of user {UserKey}", senderUserKey);
            return string.Empty;
        }
    }

    private void SendRunStarted(Guid conversationId, string runId, Guid senderUserKey, Lazy<Task<string>> senderName)
        => Guard(conversationId, () => _broadcaster.Send(
            _broadcaster.GetRecipients(conversationId, senderUserKey),
            conversationId,
            RunStartedMethod,
            async (_, _) => new CopilotWorkspaceRunStartedMessage(
                conversationId, runId, senderUserKey, await senderName.Value),
            LifecycleBytes,
            keep: true));

    // One event per call that waits, ahead of the run's end, so other members can be told who it waits for.
    private void SendApprovalsWaiting(
        Guid conversationId,
        string runId,
        Guid senderUserKey,
        Lazy<Task<string>> senderName,
        IAGUIEvent evt,
        RelayState state)
        => Guard(conversationId, () =>
        {
            foreach (var toolCallId in CopilotWorkspaceLiveRun.ApprovalCallIds(evt))
            {
                var number = ++state.Seq;
                _broadcaster.Send(
                    _broadcaster.GetRecipients(conversationId, senderUserKey),
                    conversationId,
                    AGUIEventMethod,
                    async (_, _) => new CopilotWorkspaceAGUIEventMessage(
                        conversationId,
                        runId,
                        number,
                        Serialize(
                            new CustomEvent
                            {
                                Name = CopilotWorkspaceLiveRun.ApprovalWaitingName,
                                Value = new { toolCallId, userKey = senderUserKey, userName = await senderName.Value },
                                Timestamp = (evt as RunFinishedEvent)?.Timestamp,
                            },
                            out _)),
                    LifecycleBytes);
            }
        });

    private void SendRunFinished(Guid conversationId, string runId, Guid senderUserKey, bool failed)
    {
        var message = new CopilotWorkspaceRunFinishedMessage(conversationId, runId, failed);

        Guard(conversationId, () => _broadcaster.Send(
            _broadcaster.GetRecipients(conversationId, senderUserKey),
            conversationId,
            RunFinishedMethod,
            (_, _) => Task.FromResult<object>(message),
            LifecycleBytes,
            keep: true));
    }

    private void SendEvent(
        Guid conversationId,
        string runId,
        Guid senderUserKey,
        CopilotWorkspaceLiveRun live,
        IAGUIEvent evt,
        RelayState state)
    {
        var number = 0;
        try
        {
            if (live.Project(evt) is not { } projected)
            {
                return;
            }

            // Counted whether or not anyone watches, and after the filter, so only a lost event leaves a gap.
            number = ++state.Seq;
            var recipients = _broadcaster.GetRecipients(conversationId, senderUserKey);
            if (recipients.Count == 0)
            {
                return;
            }

            if (projected.Rule == CopilotWorkspaceResultRule.Memory)
            {
                var result = (ToolCallResultEvent)projected.Event;
                _broadcaster.Send(
                    recipients,
                    conversationId,
                    AGUIEventMethod,
                    async (viewerUserKey, token) => new CopilotWorkspaceAGUIEventMessage(
                        conversationId,
                        runId,
                        number,
                        Serialize(
                            result with
                            {
                                Content = await _redactor.RedactResultForOtherAsync(result.Content, viewerUserKey, token),
                            },
                            out _)),
                    result.Content.Length);
                return;
            }

            var message = new CopilotWorkspaceAGUIEventMessage(
                conversationId, runId, number, Serialize(projected.Event, out var bytes));
            _broadcaster.Send(
                recipients, conversationId, AGUIEventMethod, (_, _) => Task.FromResult<object>(message), bytes);
        }
        catch (Exception ex)
        {
            // An event that couldn't even be filtered still takes a number, so watchers see that one is missing.
            if (number == 0)
            {
                state.Seq++;
            }

            // A steady fault would otherwise log every event of the reply.
            if (!state.HasLoggedFailure)
            {
                state.HasLoggedFailure = true;
                LogFailure(ex, conversationId);
            }
        }
    }

    // The same serialization as the SSE stream, so both have one shape.
    private static JsonElement Serialize(IAGUIEvent evt, out int bytes)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(
            evt, typeof(BaseAGUIEvent), AGUIStreamOptions.Default.JsonSerializerOptions);
        bytes = json.Length;

        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private void Guard(Guid conversationId, Action send)
    {
        try
        {
            send();
        }
        catch (Exception ex)
        {
            LogFailure(ex, conversationId);
        }
    }

    private void LogFailure(Exception ex, Guid conversationId)
        => _logger.LogWarning(ex, "Couldn't relay a reply in conversation {ConversationId}", conversationId);

    // What one run's relay keeps between events.
    private sealed class RelayState
    {
        public int Seq { get; set; }

        public bool HasLoggedFailure { get; set; }
    }
}
