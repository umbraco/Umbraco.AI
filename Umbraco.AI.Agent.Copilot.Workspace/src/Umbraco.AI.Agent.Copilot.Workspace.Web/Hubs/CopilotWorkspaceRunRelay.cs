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
/// Shows a reply to everyone watching its chat, while the sender's own stream passes through as it is.
/// Nothing here waits for a watcher or fails the run.
/// </summary>
internal sealed class CopilotWorkspaceRunRelay
{
    internal const string RunStartedMethod = "runStarted";
    internal const string AGUIEventMethod = "aguiEvent";
    internal const string RunFinishedMethod = "runFinished";
    internal const string UserMessageMethod = "userMessage";

    private const int LifecycleBytes = 256;

    private readonly CopilotWorkspaceHubBroadcaster _broadcaster;
    private readonly AIMemoryTextRedactor _redactor;
    private readonly IUserService _userService;
    private readonly ILogger<CopilotWorkspaceRunRelay> _logger;
    private readonly CopilotWorkspaceQueues _queues;

    internal CopilotWorkspaceRunRelay(
        CopilotWorkspaceHubBroadcaster broadcaster,
        AIMemoryTextRedactor redactor,
        IUserService userService,
        ILogger<CopilotWorkspaceRunRelay> logger,
        CopilotWorkspaceQueues queues)
    {
        _broadcaster = broadcaster;
        _redactor = redactor;
        _userService = userService;
        _logger = logger;
        _queues = queues;
    }

    /// <summary>
    /// Records a run that has just taken the chat's lock; see <see cref="CopilotWorkspaceQueues.Start"/>. End it
    /// once the lock is free.
    /// </summary>
    internal CopilotWorkspaceQueuedRun BeginRun(
        Guid conversationId,
        Guid senderUserKey,
        IReadOnlyCollection<Guid> messageIds)
        => _queues.Start(conversationId, senderUserKey, messageIds);

    /// <summary>Records a send refused because the lock was held; see <see cref="CopilotWorkspaceQueues.Refused"/>.</summary>
    internal void RunRefused(Guid conversationId, Guid senderUserKey, IReadOnlyCollection<Guid> messageIds)
        => _queues.Refused(conversationId, senderUserKey, messageIds);

    /// <summary>
    /// Passes <paramref name="events"/> on unchanged, sending watchers <c>runStarted</c>, a safe copy of
    /// each event, and <c>runFinished</c> once, however the stream ends. A stream nobody reads sends nothing.
    /// </summary>
    /// <param name="run">From <see cref="BeginRun"/>. Its sender's other tabs watch like anyone else; the sending tab ignores it.</param>
    /// <param name="events">The run's events, which must end only after the run is saved and its lock is free.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="sentMessages">What the sender sent, or null while it must not be shown yet.</param>
    internal async IAsyncEnumerable<IAGUIEvent> RelayAsync(
        CopilotWorkspaceQueuedRun run,
        IAsyncEnumerable<IAGUIEvent> events,
        [EnumeratorCancellation] CancellationToken cancellationToken = default,
        Func<IReadOnlyList<CopilotWorkspaceSentMessage>?>? sentMessages = null)
    {
        var (conversationId, senderUserKey, runId) = (run.ConversationId, run.SenderUserKey, run.RunId);
        var live = new CopilotWorkspaceLiveRun(runId);
        var state = new RelayState();
        var finished = false;
        var isMessageShown = sentMessages is null;

        // Looked up when a send first needs it, never on the sender's stream.
        var senderName = new Lazy<Task<string>>(() => GetSenderNameAsync(senderUserKey));

        run.Show();
        SendRunStarted(conversationId, runId, senderUserKey, senderName);

        try
        {
            await foreach (var evt in events.WithCancellation(cancellationToken))
            {
                finished |= evt is RunFinishedEvent;
                if (!isMessageShown && sentMessages!() is { } messages)
                {
                    isMessageShown = true;
                    SendUserMessages(run, senderName, messages);
                }

                SendApprovalsWaiting(conversationId, runId, senderUserKey, senderName, evt, state);
                SendEvent(conversationId, runId, live, evt, state);
                yield return evt;
            }
        }
        finally
        {
            // Runs after the events are disposed, so the lock is free here too.
            SendRunFinished(conversationId, runId, failed: !finished);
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

    // The sender's connections too: the server can't tell the sending tab from their other ones.
    private IReadOnlyList<CopilotWorkspaceHubRecipient> GetWatchers(Guid conversationId)
        => _broadcaster.GetRecipients(conversationId, Guid.Empty);

    private void SendRunStarted(Guid conversationId, string runId, Guid senderUserKey, Lazy<Task<string>> senderName)
        => Guard(conversationId, () => _broadcaster.Send(
            GetWatchers(conversationId),
            conversationId,
            RunStartedMethod,
            async (_, _) => new CopilotWorkspaceRunStartedMessage(
                conversationId, runId, senderUserKey, await senderName.Value),
            LifecycleBytes,
            keep: true));

    private void SendUserMessages(
        CopilotWorkspaceQueuedRun run,
        Lazy<Task<string>> senderName,
        IReadOnlyList<CopilotWorkspaceSentMessage> messages)
        => Guard(run.ConversationId, () =>
        {
            // First, so a tab that starts watching now is told too.
            run.Sent(messages);

            foreach (var sent in messages)
            {
                _broadcaster.Send(
                    GetWatchers(run.ConversationId),
                    run.ConversationId,
                    UserMessageMethod,
                    async (_, _) => new CopilotWorkspaceUserMessage(
                        run.ConversationId,
                        run.RunId,
                        run.SenderUserKey,
                        await senderName.Value,
                        sent.MessageId,
                        sent.Text,
                        sent.AttachmentNames),
                    LifecycleBytes + sent.Text.Length,
                    keep: true);
            }
        });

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
                    GetWatchers(conversationId),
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

    private void SendRunFinished(Guid conversationId, string runId, bool failed)
    {
        var message = new CopilotWorkspaceRunFinishedMessage(conversationId, runId, failed);

        Guard(conversationId, () => _broadcaster.Send(
            GetWatchers(conversationId),
            conversationId,
            RunFinishedMethod,
            (_, _) => Task.FromResult<object>(message),
            LifecycleBytes,
            keep: true));
    }

    private void SendEvent(
        Guid conversationId,
        string runId,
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
            var recipients = GetWatchers(conversationId);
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
