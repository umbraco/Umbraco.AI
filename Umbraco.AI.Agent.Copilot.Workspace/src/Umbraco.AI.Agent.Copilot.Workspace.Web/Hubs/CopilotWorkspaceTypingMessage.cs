namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Another member is typing in a chat.
/// </summary>
internal sealed record CopilotWorkspaceTypingMessage(Guid ConversationId, Guid UserKey, string UserName);
