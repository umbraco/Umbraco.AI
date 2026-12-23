using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Makes the hub check access again as soon as someone loses it. A project change can affect any of its chats,
/// so every kept answer is dropped.
/// </summary>
internal sealed class CopilotWorkspaceHubMembershipHandler :
    INotificationHandler<AIConversationMembersChangedNotification>,
    INotificationHandler<AIProjectMembersChangedNotification>,
    INotificationHandler<AIConversationDeletedNotification>,
    INotificationHandler<AIProjectDeletedNotification>
{
    private readonly CopilotWorkspaceHubMembers _members;

    public CopilotWorkspaceHubMembershipHandler(CopilotWorkspaceHubMembers members) => _members = members;

    public void Handle(AIConversationMembersChangedNotification notification) => _members.Invalidate();

    public void Handle(AIProjectMembersChangedNotification notification) => _members.Invalidate();

    public void Handle(AIConversationDeletedNotification notification) => _members.Invalidate();

    public void Handle(AIProjectDeletedNotification notification) => _members.Invalidate();
}
