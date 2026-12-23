using System.Text.Json;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>Another member's reply has started.</summary>
internal sealed record CopilotWorkspaceRunStartedMessage(
    Guid ConversationId,
    string RunId,
    Guid SenderUserKey,
    string SenderName);

/// <summary>
/// One AG-UI event of another member's reply, in the shape the SSE stream uses. <paramref name="Seq"/> counts
/// up per run, so a gap means an event was lost.
/// </summary>
internal sealed record CopilotWorkspaceAGUIEventMessage(
    Guid ConversationId,
    string RunId,
    int Seq,
    JsonElement Event);

/// <summary>Another member's reply has ended, and what it saved can be read.</summary>
internal sealed record CopilotWorkspaceRunFinishedMessage(Guid ConversationId, string RunId, bool Failed);
