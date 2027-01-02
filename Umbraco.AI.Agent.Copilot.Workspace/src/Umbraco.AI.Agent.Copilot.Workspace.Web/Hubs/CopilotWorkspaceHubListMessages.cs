using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>What changed about a chat or a project, as the client reads it.</summary>
internal static class CopilotWorkspaceListChanges
{
    public const string Archive = "archive";
    public const string Attachments = "attachments";
    public const string ConversationAdded = "conversationAdded";
    public const string Deleted = "deleted";
    public const string Members = "members";
    public const string Project = "project";
    public const string Title = "title";
}

/// <summary>Something about a chat changed: the tab reads it again.</summary>
internal sealed record CopilotWorkspaceConversationChangedMessage(Guid ConversationId, string Change);

/// <summary>Something about a project changed.</summary>
/// <param name="ProjectId">The project.</param>
/// <param name="Change">One of <see cref="CopilotWorkspaceListChanges"/>.</param>
/// <param name="Conversation">
/// The new chat, as the recipient's own list would give it. Only for a chat that was added.
/// </param>
internal sealed record CopilotWorkspaceProjectChangedMessage(
    Guid ProjectId,
    string Change,
    ConversationResponseModel? Conversation = null);

/// <summary>The recipient can no longer open a chat or a project: they were removed, or it was deleted.</summary>
internal sealed record CopilotWorkspaceAccessRemovedMessage(Guid? ConversationId, Guid? ProjectId);
