using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Models;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>One run in a chat, as the queue knows it.</summary>
internal sealed class CopilotWorkspaceQueuedRun(
    CopilotWorkspaceQueues queues,
    Guid conversationId,
    Guid senderUserKey,
    string runId)
{
    public Guid ConversationId { get; } = conversationId;

    public Guid SenderUserKey { get; } = senderUserKey;

    public string RunId { get; } = runId;

    /// <summary>Whether the reply finished without asking the sender for anything.</summary>
    public bool AskedNothing { get; private set; }

    /// <summary>Takes the event the reply closes with. Call it before <see cref="End"/>.</summary>
    public void Closing(IAGUIEvent closing)
        => AskedNothing = closing is RunFinishedEvent { Outcome: AGUIRunOutcomeSuccess };

    /// <summary>
    /// Lets <c>Watch</c> report the run. Only once it is being shown to watchers, so every run a watcher is
    /// told about also ends for them.
    /// </summary>
    public void Show() => queues.Show(this);

    /// <summary>Lets <c>Watch</c> report what the sender sent; see <see cref="CopilotWorkspaceSentMessages"/>.</summary>
    public void Sent(IReadOnlyList<CopilotWorkspaceSentMessage> messages) => queues.Sent(this, messages);

    /// <summary>Gives the next queued message its turn. Call it once the run's lock is free.</summary>
    public void End() => queues.End(this);
}
