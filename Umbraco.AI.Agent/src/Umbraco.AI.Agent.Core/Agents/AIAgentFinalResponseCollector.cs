using System.Text;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Events.Messages;
using Umbraco.AI.AGUI.Events.Tools;
using Umbraco.AI.AGUI.Models;

namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// Collects an agent run's final answer: the assistant text after the last tool call, which is
/// the reply the user sees. Text written before a tool call is a lead-in, not the answer, so a
/// tool call starts the answer again. A run that stops for an approval or a frontend tool has no
/// final answer yet.
/// </summary>
internal sealed class AIAgentFinalResponseCollector
{
    private readonly StringBuilder _text = new();
    private bool _interrupted;

    /// <summary>
    /// Gets the final answer, or null when there is none.
    /// </summary>
    public string? Text => _interrupted ? null : AsAnswer(_text.ToString());

    /// <summary>
    /// Observes one AG-UI event from a streamed run.
    /// </summary>
    public void Observe(IAGUIEvent evt)
    {
        switch (evt)
        {
            case TextMessageChunkEvent { Role: null or AGUITextMessageRole.Assistant } chunk:
                _text.Append(chunk.Delta);
                break;
            case TextMessageContentEvent content:
                _text.Append(content.Delta);
                break;
            case ToolCallChunkEvent or ToolCallStartEvent or ToolCallResultEvent:
                _text.Clear();
                break;
            case RunFinishedEvent { Outcome: AGUIRunOutcomeInterrupt }:
                _interrupted = true;
                break;
        }
    }

    /// <summary>
    /// Observes one update from a streamed run.
    /// </summary>
    public void Observe(AgentResponseUpdate update)
    {
        // A tool call ends any lead-in text, including text sent alongside it.
        if (update.Contents.Any(IsToolContent))
        {
            _text.Clear();
            return;
        }

        if (update.Role is null || update.Role == ChatRole.Assistant)
        {
            _text.Append(update.Text);
        }
    }

    /// <summary>
    /// Gets the final answer from the messages of a run that did not stream.
    /// </summary>
    public static string? FromMessages(IEnumerable<ChatMessage> messages)
    {
        var collector = new AIAgentFinalResponseCollector();
        foreach (ChatMessage message in messages)
        {
            if (message.Contents.Any(IsToolContent))
            {
                collector._text.Clear();
                continue;
            }

            if (message.Role == ChatRole.Assistant)
            {
                collector._text.Append(message.Text);
            }
        }

        return collector.Text;
    }

    private static bool IsToolContent(AIContent content)
        => content is FunctionCallContent or FunctionResultContent or ToolApprovalRequestContent;

    private static string? AsAnswer(string text)
        => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
