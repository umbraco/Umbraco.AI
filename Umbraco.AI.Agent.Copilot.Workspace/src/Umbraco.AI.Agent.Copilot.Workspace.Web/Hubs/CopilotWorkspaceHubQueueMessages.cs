namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>A message to queue, as a tab sends it. Who sent it and when is decided here, not by the client.</summary>
/// <param name="Id">The id the tab will send the message with, as its AG-UI message id.</param>
/// <param name="Content">The message text.</param>
/// <param name="SeenRequests">
/// The tool call ids of the approval requests waiting for the sender that the chat showed while it was typed. A
/// message that saw every request still waiting isn't held: it cancels them when its turn comes.
/// </param>
internal sealed record CopilotWorkspaceQueueItem(Guid Id, string? Content, IReadOnlyList<string>? SeenRequests = null);

/// <summary>A message waiting for its turn.</summary>
internal sealed record CopilotWorkspaceQueuedMessage(
    Guid Id,
    Guid SenderUserKey,
    string SenderName,
    string Content,
    DateTimeOffset DateQueued,
    bool WaitingForApproval = false);

/// <summary>The reply running in a chat.</summary>
internal sealed record CopilotWorkspaceActiveRun(
    string RunId,
    Guid SenderUserKey,
    string SenderName,
    IReadOnlyList<CopilotWorkspaceSentMessage>? Messages = null);

/// <summary>What a tab needs to know about a chat when it starts watching it.</summary>
internal sealed record CopilotWorkspaceWatchState(
    CopilotWorkspaceActiveRun? ActiveRun,
    IReadOnlyList<CopilotWorkspaceQueuedMessage> Queue);

/// <summary>The whole queue of a chat, oldest first.</summary>
internal sealed record CopilotWorkspaceQueueChangedMessage(
    Guid ConversationId,
    IReadOnlyList<CopilotWorkspaceQueuedMessage> Queue);

/// <summary>The queued message's turn has come: the tab holding it sends it now.</summary>
internal sealed record CopilotWorkspaceYourTurnMessage(Guid ConversationId, Guid ItemId);
