using System.Text.Json;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Events.Messages;
using Umbraco.AI.AGUI.Events.Special;
using Umbraco.AI.AGUI.Events.Tools;
using Umbraco.AI.AGUI.Models;
using Umbraco.AI.AGUI.Streaming;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>What a member other than the sender may see of a tool result.</summary>
internal enum CopilotWorkspaceResultRule
{
    /// <summary>The event is as it is.</summary>
    None,

    /// <summary>It may hold memory text, so each watcher's own rights decide.</summary>
    Memory,

    /// <summary>The tool that made it isn't known, so nothing of it is shown.</summary>
    Hidden,
}

/// <summary>A copy of an event that other members may get.</summary>
internal readonly record struct CopilotWorkspaceLiveEvent(IAGUIEvent Event, CopilotWorkspaceResultRule Rule);

/// <summary>
/// Turns the sender's events of one run into what other members may see of them. It is an allowlist: an event
/// is rebuilt from the fields known to be safe, and anything else, new event types included, is held back.
/// </summary>
/// <remarks>Stateful, for one run's events in order. The given events are never changed.</remarks>
internal sealed class CopilotWorkspaceLiveRun
{
    internal const string ErrorMessage = "This reply failed.";
    internal const string ErrorCode = "Unknown";

    /// <summary>The custom event that says a tool call waits for someone's approval.</summary>
    internal const string ApprovalWaitingName = "approval_waiting";

    private const string ApprovalReason = "human_approval";

    private const string NoArguments = "{}";

    // Tool call id to whether its text is private. An id once private stays so, as ids can repeat.
    private readonly Dictionary<string, bool> _calls = new(StringComparer.Ordinal);
    // Message id to whether its text shows. An id once held back stays so.
    private readonly Dictionary<string, bool> _messages = new(StringComparer.Ordinal);
    private readonly string _runId;

    public CopilotWorkspaceLiveRun(string runId) => _runId = runId;

    /// <summary>
    /// The tool calls <paramref name="evt"/> pauses the run for until they are approved. Only their ids: what
    /// answers them stays with the sender. A frontend tool the browser runs isn't an approval.
    /// </summary>
    public static IReadOnlyList<string> ApprovalCallIds(IAGUIEvent evt)
        => evt is RunFinishedEvent { Outcome: AGUIRunOutcomeInterrupt interrupted }
            ? interrupted.Interrupts
                .Where(i => i.Reason == ApprovalReason && !string.IsNullOrEmpty(i.ToolCallId))
                .Select(i => i.ToolCallId!)
                .ToList()
            : [];

    /// <summary>The copy of <paramref name="evt"/> for other members, or null to hold it back.</summary>
    public CopilotWorkspaceLiveEvent? Project(IAGUIEvent evt)
        => evt switch
        {
            RunStartedEvent e => Show(new RunStartedEvent { ThreadId = e.ThreadId, RunId = _runId, Timestamp = e.Timestamp }),

            // Always "success": interrupts are the sender's to answer, and carry what answers them.
            RunFinishedEvent e => Show(new RunFinishedEvent
            {
                ThreadId = e.ThreadId,
                RunId = _runId,
                Outcome = new AGUIRunOutcomeSuccess(),
                Timestamp = e.Timestamp,
            }),
            RunErrorEvent e => Show(new RunErrorEvent { Message = ErrorMessage, Code = ErrorCode, Timestamp = e.Timestamp }),

            TextMessageStartEvent e when Introduce(e.MessageId, e.Role) => Show(new TextMessageStartEvent
            {
                MessageId = e.MessageId,
                Role = e.Role,
                Timestamp = e.Timestamp,
            }),
            TextMessageContentEvent e when IsShown(e.MessageId) => Show(new TextMessageContentEvent
            {
                MessageId = e.MessageId,
                Delta = Text(e.Delta),
                Timestamp = e.Timestamp,
            }),
            TextMessageEndEvent e when IsShown(e.MessageId)
                => Show(new TextMessageEndEvent { MessageId = e.MessageId, Timestamp = e.Timestamp }),
            TextMessageChunkEvent e when IsShownChunk(e)
                => Show(new TextMessageChunkEvent
                {
                    MessageId = e.MessageId,
                    Role = e.Role,
                    Delta = e.Delta is null ? null : Text(e.Delta),
                    Timestamp = e.Timestamp,
                }),

            ToolCallStartEvent e => ProjectStart(e),
            ToolCallArgsEvent e when _calls.TryGetValue(e.ToolCallId, out var isPrivate) && !isPrivate
                => Show(new ToolCallArgsEvent { ToolCallId = e.ToolCallId, Delta = e.Delta, Timestamp = e.Timestamp }),
            ToolCallEndEvent e => Show(new ToolCallEndEvent { ToolCallId = e.ToolCallId, Timestamp = e.Timestamp }),
            ToolCallChunkEvent { ToolCallName.Length: > 0 } e => ProjectChunk(e),
            ToolCallResultEvent e => ProjectResult(e),

            CustomEvent { Name: AGUIAgentSelectedEvent.Name } e => ProjectAgentSelected(e),

            _ => null,
        };

    private static CopilotWorkspaceLiveEvent Show(IAGUIEvent evt) => new(evt, CopilotWorkspaceResultRule.None);

    // A provider error streamed as reply text quotes the provider, which is for the sender only.
    private static string Text(string delta)
        => delta.StartsWith(AGUIStreamingService.ProviderErrorTextPrefix, StringComparison.Ordinal)
            ? $"{AGUIStreamingService.ProviderErrorTextPrefix}]\n\n"
            : delta;

    private static bool IsMemoryTool(string name)
        => name.Equals(AIMemoryTools.RememberName, StringComparison.OrdinalIgnoreCase)
           || name.Equals(AIMemoryTools.ForgetName, StringComparison.OrdinalIgnoreCase);

    // Records a message by the role it came with, and says whether its text shows.
    private bool Introduce(string? messageId, AGUITextMessageRole role)
    {
        var isAssistant = role == AGUITextMessageRole.Assistant;
        if (string.IsNullOrEmpty(messageId))
        {
            return isAssistant;
        }

        return _messages[messageId] = isAssistant && _messages.GetValueOrDefault(messageId, true);
    }

    // A chunk either introduces its message by role, or continues a known one.
    private bool IsShownChunk(TextMessageChunkEvent chunk)
        => chunk.Role is AGUITextMessageRole role ? Introduce(chunk.MessageId, role) : IsShown(chunk.MessageId);

    // Only a message known to be the assistant's.
    private bool IsShown(string? messageId)
        => !string.IsNullOrEmpty(messageId) && _messages.GetValueOrDefault(messageId);

    // Records a call and says whether its arguments are private.
    private bool Record(string? callId, string name)
    {
        var isPrivate = IsMemoryTool(name);
        if (string.IsNullOrEmpty(callId))
        {
            return true;
        }

        _calls[callId] = isPrivate || _calls.GetValueOrDefault(callId);
        return _calls[callId];
    }

    private CopilotWorkspaceLiveEvent ProjectStart(ToolCallStartEvent e)
    {
        Record(e.ToolCallId, e.ToolCallName);
        return Show(new ToolCallStartEvent
        {
            ToolCallId = e.ToolCallId,
            ToolCallName = e.ToolCallName,
            ParentMessageId = e.ParentMessageId,
            Timestamp = e.Timestamp,
        });
    }

    private CopilotWorkspaceLiveEvent ProjectChunk(ToolCallChunkEvent e)
    {
        var isPrivate = Record(e.ToolCallId, e.ToolCallName!);
        return Show(new ToolCallChunkEvent
        {
            ToolCallId = e.ToolCallId,
            ToolCallName = e.ToolCallName,
            ParentMessageId = e.ParentMessageId,
            Delta = isPrivate ? NoArguments : e.Delta,
            Timestamp = e.Timestamp,
        });
    }

    private CopilotWorkspaceLiveEvent ProjectResult(ToolCallResultEvent e)
    {
        var rule = !_calls.TryGetValue(e.ToolCallId, out var isPrivate)
            ? CopilotWorkspaceResultRule.Hidden
            : isPrivate || AIMemoryTextRedactor.IsMemoryShaped(e.Content)
                ? CopilotWorkspaceResultRule.Memory
                : CopilotWorkspaceResultRule.None;

        return new CopilotWorkspaceLiveEvent(
            new ToolCallResultEvent
            {
                MessageId = e.MessageId,
                ToolCallId = e.ToolCallId,
                // Hidden content is dropped here, so it is never queued.
                Content = rule == CopilotWorkspaceResultRule.Hidden ? AIMemoryTextRedactor.HiddenResult() : e.Content,
                Role = e.Role,
                Timestamp = e.Timestamp,
            },
            rule);
    }

    private static CopilotWorkspaceLiveEvent? ProjectAgentSelected(CustomEvent e)
    {
        var value = JsonSerializer.SerializeToElement(e.Value, AGUIStreamOptions.Default.JsonSerializerOptions);
        if (value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // Which agent answers; not which selector picked it, or why.
        var safe = value.EnumerateObject()
            .Where(p => p.Name is "agentId" or "agentName" or "agentAlias")
            .ToDictionary(p => p.Name, p => p.Value);

        return Show(new CustomEvent { Name = e.Name, Value = safe, Timestamp = e.Timestamp });
    }
}
