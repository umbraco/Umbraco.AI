using System.Collections.Concurrent;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// What one run on a conversation has produced so far, kept on the server so it can still be saved when the run
/// is stopped or fails. MAF only hands the history provider a run that finished. Nothing here comes from the
/// request except what the run was given after it was filtered.
/// </summary>
internal sealed class AIRunRecorder
{
    /// <summary>The runtime context key the recorder travels under, so the chat pipeline can feed it.</summary>
    internal const string ContextKey = "Umbraco.AI.Agent.Conversations.RunRecorder";

    private readonly List<ChatResponseUpdate> _updates = [];

    private readonly ConcurrentQueue<AIFinishedCall> _finishedCalls = new();

    /// <summary>Saves the run; set once the run is bound to a conversation.</summary>
    internal Func<CancellationToken, Task>? Save { get; set; }

    internal AIRecordedRun? Run { get; private set; }

    /// <summary>Whether the run still holds the chat's lock; set once the run is bound to a conversation.</summary>
    internal Func<CancellationToken, Task<bool>>? HoldsLock { get; set; }

    /// <summary>What to do before a tool that needs approval runs; set once the history is read.</summary>
    internal Func<FunctionCallContent, CancellationToken, Task>? ToolStarting { get; set; }

    internal IReadOnlyList<ChatResponseUpdate> Updates => _updates;

    /// <summary>
    /// The tool calls that have finished. The tool loop only reports results once every call of a model turn has,
    /// so a run cut short in between would otherwise lose them.
    /// </summary>
    internal IReadOnlyCollection<AIFinishedCall> FinishedCalls => _finishedCalls;

    internal bool IsStored { get; private set; }

    internal bool IsBlocked { get; private set; }

    /// <summary>Whether the run got as far as the model pipeline, so which guardrails apply is known.</summary>
    internal bool GuardrailsKnown { get; private set; }

    internal bool HasInputGuardrails { get; private set; }

    internal bool HasOutputGuardrails { get; private set; }

    /// <summary>
    /// Whether there is anything to save: the run started, nothing else stored it, no guardrail blocked it, and
    /// any input guardrail has passed it (the model has answered at all).
    /// </summary>
    internal bool NeedsSave
        => Run is not null
            && !IsStored
            && !IsBlocked
            && GuardrailsKnown
            && (!HasInputGuardrails || _updates.Count > 0);

    internal void Start(AIRecordedRun run) => Run = run;

    internal void GuardrailsResolved(bool input, bool output)
    {
        GuardrailsKnown = true;
        HasInputGuardrails |= input;
        HasOutputGuardrails |= output;
    }

    internal void Add(ChatResponseUpdate update) => _updates.Add(update);

    // Calls of one turn may run in parallel.
    internal void Finished(FunctionCallContent call, object? result) => _finishedCalls.Enqueue(new(call, result));

    internal void Blocked() => IsBlocked = true;

    internal void Stored() => IsStored = true;
}

/// <summary>A tool call that has finished, and the result the model is to be given for it.</summary>
internal sealed record AIFinishedCall(FunctionCallContent Call, object? Result);

/// <summary>What a run started with.</summary>
/// <param name="Agent">The agent that serializes <paramref name="Session"/>.</param>
/// <param name="Session">The run's session.</param>
/// <param name="ConversationId">The conversation.</param>
/// <param name="SenderUserKey">Whose run it is.</param>
/// <param name="AgentId">The Umbraco agent replying.</param>
/// <param name="RequestMessages">The messages the run was given, without the stored history.</param>
internal sealed record AIRecordedRun(
    AIAgent Agent,
    AgentSession? Session,
    Guid ConversationId,
    Guid? SenderUserKey,
    Guid? AgentId,
    IReadOnlyList<ChatMessage> RequestMessages);
