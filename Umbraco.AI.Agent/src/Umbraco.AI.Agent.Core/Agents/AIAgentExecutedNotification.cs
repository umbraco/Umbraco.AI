using Microsoft.Extensions.AI;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// Published after an AIAgent execution completes (not cancelable).
/// </summary>
public sealed class AIAgentExecutedNotification : StatefulNotification
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIAgentExecutedNotification"/> class.
    /// </summary>
    /// <param name="agent">The agent that was executed.</param>
    /// <param name="chatMessages">The chat messages for this execution.</param>
    /// <param name="duration">The execution duration.</param>
    /// <param name="isSuccess">Whether the execution completed successfully.</param>
    /// <param name="messages">Event messages from the execution operation.</param>
    public AIAgentExecutedNotification(
        AIAgent agent,
        IReadOnlyList<ChatMessage> chatMessages,
        TimeSpan duration,
        bool isSuccess,
        EventMessages messages)
    {
        Agent = agent;
        ChatMessages = chatMessages;
        Duration = duration;
        IsSuccess = isSuccess;
        Messages = messages;
    }

    /// <summary>
    /// Gets the agent that was executed.
    /// </summary>
    public AIAgent Agent { get; }

    /// <summary>
    /// Gets the chat messages for this execution.
    /// </summary>
    public IReadOnlyList<ChatMessage> ChatMessages { get; }

    /// <summary>
    /// Gets the execution duration.
    /// </summary>
    public TimeSpan Duration { get; }

    /// <summary>
    /// Gets whether the execution completed successfully.
    /// </summary>
    public bool IsSuccess { get; }

    /// <summary>
    /// Gets the event messages.
    /// </summary>
    public EventMessages Messages { get; }

    /// <summary>
    /// Gets the agent's final answer: the assistant text after the last tool call, as the user
    /// sees it. Null when the run didn't succeed, stopped for an approval or frontend tool, or
    /// produced no text.
    /// </summary>
    public string? ResponseText { get; init; }

    /// <summary>
    /// Gets whether the execution stopped because it was cancelled (for example, the user stopped
    /// the run or the request was aborted) rather than because it failed.
    /// <see cref="IsSuccess"/> is false for a cancelled execution too.
    /// </summary>
    public bool IsCancelled { get; init; }

    /// <summary>
    /// Gets the exception that caused the execution to fail, if any.
    /// Null when <see cref="IsSuccess"/> is true or when the failure did not surface as an exception.
    /// </summary>
    public Exception? Exception { get; init; }

    /// <summary>
    /// Gets the id of the surface that drove this execution (e.g. the Copilot Workspace surface), if any.
    /// Null for executions with no associated surface. Additive; existing consumers are unaffected.
    /// </summary>
    public string? ExecutionSurfaceId { get; init; }

    /// <summary>
    /// Gets the id of the persisted conversation this execution belonged to, if any. Populated for
    /// surfaces with server-side conversation persistence (Copilot Workspace); null otherwise.
    /// </summary>
    public Guid? ConversationId { get; init; }
}
