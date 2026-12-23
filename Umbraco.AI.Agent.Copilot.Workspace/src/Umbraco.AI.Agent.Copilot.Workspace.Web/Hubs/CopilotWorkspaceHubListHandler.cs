using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Tells members' open tabs that their lists are out of date. Every handler only queues work, so none of them
/// delays or fails the change that was made.
/// </summary>
/// <remarks>
/// A change goes to the owner and collaborators. Who they could be is read once per change, after the change
/// has gone through, and each is asked about again when it is sent. Viewers are only told that they lost access,
/// or that their own access changed. Who lost or gained a chat that moved is told apart from the note
/// <see cref="CopilotWorkspaceHubAudienceHandler"/> took before the move.
/// </remarks>
internal sealed class CopilotWorkspaceHubListHandler :
    INotificationHandler<AIConversationSavedNotification>,
    INotificationHandler<AIConversationShareCreatedNotification>,
    INotificationHandler<AIConversationMembersChangedNotification>,
    INotificationHandler<AIConversationDeletedNotification>,
    INotificationHandler<AIProjectSavedNotification>,
    INotificationHandler<AIProjectShareCreatedNotification>,
    INotificationHandler<AIProjectMembersChangedNotification>,
    INotificationHandler<AIProjectDeletedNotification>
{
    internal const string ConversationChangedMethod = "conversationChanged";
    internal const string ProjectChangedMethod = "projectChanged";
    internal const string AccessRemovedMethod = "accessRemoved";

    private readonly CopilotWorkspaceHubConnections _connections;
    private readonly CopilotWorkspaceHubBroadcaster _broadcaster;
    private readonly CopilotWorkspaceHubMembers _members;
    private readonly ICopilotWorkspaceHubAccess _access;
    private readonly CopilotWorkspaceQueues _queues;
    private readonly ILogger<CopilotWorkspaceHubListHandler> _logger;

    public CopilotWorkspaceHubListHandler(
        CopilotWorkspaceHubConnections connections,
        CopilotWorkspaceHubBroadcaster broadcaster,
        CopilotWorkspaceHubMembers members,
        ICopilotWorkspaceHubAccess access,
        CopilotWorkspaceQueues queues,
        ILogger<CopilotWorkspaceHubListHandler> logger)
    {
        _connections = connections;
        _broadcaster = broadcaster;
        _members = members;
        _access = access;
        _queues = queues;
        _logger = logger;
    }

    public void Handle(AIConversationSavedNotification notification)
        => Guard(() =>
        {
            var conversation = notification.Entity;
            if (notification.Change.HasFlag(AIConversationSaveChange.Created))
            {
                if (conversation.ProjectId is { } projectId)
                {
                    ConversationAdded(projectId, conversation.Id);
                }

                return;
            }

            if (notification.Change.HasFlag(AIConversationSaveChange.Moved))
            {
                Moved(conversation.Id, conversation.ProjectId, CopilotWorkspaceHubAudience.ReadFrom(notification.State));
            }

            if (notification.Change.HasFlag(AIConversationSaveChange.Archived))
            {
                ConversationChanged(conversation.Id, CopilotWorkspaceListChanges.Archive, []);
            }

            if (notification.Change.HasFlag(AIConversationSaveChange.Title))
            {
                ConversationChanged(conversation.Id, CopilotWorkspaceListChanges.Title, []);
            }

            if (notification.Change.HasFlag(AIConversationSaveChange.Attachments))
            {
                ConversationChanged(conversation.Id, CopilotWorkspaceListChanges.Attachments, []);
            }
        });

    public void Handle(AIConversationShareCreatedNotification notification)
        => Guard(() =>
        {
            // A kept "no" must not hide the change from the person just added.
            _members.Invalidate();
            ConversationChanged(notification.Share.ConversationId, CopilotWorkspaceListChanges.Members, []);
        });

    public void Handle(AIConversationMembersChangedNotification notification)
        => Guard(() =>
        {
            _members.Invalidate();
            AccessRemoved(notification.RemovedUserKeys, notification.ConversationId, null);
            _queues.Recheck(notification.ConversationId);
            ConversationChanged(
                notification.ConversationId, CopilotWorkspaceListChanges.Members, notification.ChangedUserKeys);
        });

    public void Handle(AIConversationDeletedNotification notification)
        => Guard(() =>
        {
            _members.Invalidate();
            _queues.Recheck(notification.EntityId);
            if (CopilotWorkspaceHubAudience.ReadFrom(notification.State) is { } audience)
            {
                SendToAll(
                    audience.Members,
                    ConversationChangedMethod,
                    new CopilotWorkspaceConversationChangedMessage(
                        notification.EntityId, CopilotWorkspaceListChanges.Deleted));
                AccessRemoved(audience.Everyone, notification.EntityId, null);
            }
        });

    public void Handle(AIProjectShareCreatedNotification notification)
        => Guard(() =>
        {
            _members.Invalidate();
            ProjectChanged(notification.Share.ProjectId, CopilotWorkspaceListChanges.Members, []);
        });

    public void Handle(AIProjectMembersChangedNotification notification)
        => Guard(() =>
        {
            _members.Invalidate();
            AccessRemoved(notification.RemovedUserKeys, null, notification.ProjectId);

            // It doesn't say which chats are in the project, so every chat with a queue is checked.
            _queues.Recheck();
            ProjectChanged(notification.ProjectId, CopilotWorkspaceListChanges.Members, notification.ChangedUserKeys);
        });

    public void Handle(AIProjectSavedNotification notification)
        => Guard(() =>
        {
            if (notification.Change.HasFlag(AIProjectSaveChange.Name))
            {
                ProjectChanged(notification.Entity.Id, CopilotWorkspaceListChanges.Title, []);
            }

            if (notification.Change.HasFlag(AIProjectSaveChange.Attachments))
            {
                ProjectChanged(notification.Entity.Id, CopilotWorkspaceListChanges.Attachments, []);
            }
        });

    public void Handle(AIProjectDeletedNotification notification)
        => Guard(() =>
        {
            _members.Invalidate();
            if (CopilotWorkspaceHubAudience.ReadFrom(notification.State) is { } audience)
            {
                SendToAll(
                    audience.Members,
                    ProjectChangedMethod,
                    new CopilotWorkspaceProjectChangedMessage(
                        notification.EntityId, CopilotWorkspaceListChanges.Deleted));
                AccessRemoved(audience.Everyone, null, notification.EntityId);
            }
        });

    // To members, and to those whose own access changed, who may now only be able to read.
    private void ConversationChanged(Guid conversationId, string change, IReadOnlyList<Guid> changedUserKeys)
    {
        var message = new CopilotWorkspaceConversationChangedMessage(conversationId, change);

        SendToAudience(
            token => _access.GetChatAudienceAsync(conversationId, token),
            changedUserKeys,
            userKey =>
            {
                var isChanged = changedUserKeys.Contains(userKey);
                _broadcaster.SendToUsers(
                    [userKey],
                    ConversationChangedMethod,
                    async (key, token) => isChanged
                        ? await _access.GetChatAccessAsync(conversationId, key, token) > AIConversationAccessLevel.None
                        : await _members.IsMemberAsync(conversationId, key, token),
                    (_, _) => Task.FromResult<object?>(message),
                    (conversationId, change, isChanged));
            });
    }

    // Who had the chat before is only in the note. Without one, nobody can be told that they lost it.
    private void Moved(Guid conversationId, Guid? projectId, CopilotWorkspaceHubAudience? before)
    {
        _members.Invalidate();
        _queues.Recheck(conversationId);

        var changed = new CopilotWorkspaceConversationChangedMessage(conversationId, CopilotWorkspaceListChanges.Project);
        var removed = new CopilotWorkspaceAccessRemovedMessage(conversationId, null);

        SendToAudience(
            token => _access.GetChatAudienceAsync(conversationId, token),
            before?.Everyone ?? [],
            userKey =>
            {
                if (before?.Everyone.Contains(userKey) == true)
                {
                    _broadcaster.SendToUsers(
                        [userKey],
                        AccessRemovedMethod,
                        async (key, token) => await _access.GetChatAccessAsync(conversationId, key, token)
                            == AIConversationAccessLevel.None,
                        (_, _) => Task.FromResult<object?>(removed));
                }

                if (before?.Members.Contains(userKey) == true)
                {
                    // One who can now only read it is told too: their access changed.
                    _broadcaster.SendToUsers(
                        [userKey],
                        ConversationChangedMethod,
                        async (key, token) => await _access.GetChatAccessAsync(conversationId, key, token)
                            > AIConversationAccessLevel.None,
                        (_, _) => Task.FromResult<object?>(changed),
                        (conversationId, changed.Change));
                }
                else if (projectId is { } into)
                {
                    SendConversationAdded(userKey, into, conversationId);
                }
            });
    }

    private void ProjectChanged(Guid projectId, string change, IReadOnlyList<Guid> changedUserKeys)
    {
        var message = new CopilotWorkspaceProjectChangedMessage(projectId, change);

        SendToAudience(
            token => _access.GetProjectAudienceAsync(projectId, token),
            changedUserKeys,
            userKey =>
            {
                var isChanged = changedUserKeys.Contains(userKey);
                var needed = isChanged ? AIConversationAccessLevel.Viewer : AIConversationAccessLevel.Collaborator;
                _broadcaster.SendToUsers(
                    [userKey],
                    ProjectChangedMethod,
                    async (key, token) => await _access.GetProjectAccessAsync(projectId, key, token) >= needed,
                    (_, _) => Task.FromResult<object?>(message),
                    (projectId, message.Change, isChanged));
            });
    }

    private void ConversationAdded(Guid projectId, Guid conversationId)
        => SendToAudience(
            token => _access.GetProjectAudienceAsync(projectId, token),
            [],
            userKey => SendConversationAdded(userKey, projectId, conversationId));

    private void SendConversationAdded(Guid userKey, Guid projectId, Guid conversationId)
        => _broadcaster.SendToUsers(
            [userKey],
            ProjectChangedMethod,
            async (key, token) =>
                await _access.GetProjectAccessAsync(projectId, key, token) >= AIConversationAccessLevel.Collaborator,
            async (key, token) => await _access.GetListedChatAsync(conversationId, projectId, key, token) is { } chat
                ? new CopilotWorkspaceProjectChangedMessage(
                    projectId, CopilotWorkspaceListChanges.ConversationAdded, chat)
                : null);

    // Calls send for each connected user among those read and those named, so nobody else is asked about or has
    // anything queued. Those named are told even when the read fails or no longer has them.
    private void SendToAudience(
        Func<CancellationToken, Task<IReadOnlyCollection<Guid>>> readAudience,
        IReadOnlyList<Guid> alsoTo,
        Action<Guid> send)
    {
        if (_connections.GetUsers().Count == 0)
        {
            return;
        }

        _broadcaster.RunInOrder(async () =>
        {
            IReadOnlyCollection<Guid> audience = [];
            try
            {
                audience = await readAudience(CancellationToken.None);
            }
            catch (Exception ex)
            {
                LogFailure(ex);
            }

            Guard(() =>
            {
                foreach (var userKey in audience.Union(alsoTo).Intersect(_connections.GetUsers()))
                {
                    send(userKey);
                }
            });
        });
    }

    // Not asked about: these people would fail every access check.
    private void AccessRemoved(IReadOnlyList<Guid> userKeys, Guid? conversationId, Guid? projectId)
        => SendToAll(userKeys, AccessRemovedMethod, new CopilotWorkspaceAccessRemovedMessage(conversationId, projectId));

    private void SendToAll(IReadOnlyList<Guid> userKeys, string method, object message)
        => _broadcaster.SendToUsers(
            userKeys,
            method,
            (_, _) => Task.FromResult<bool?>(true),
            (_, _) => Task.FromResult<object?>(message));

    private void Guard(Action notify)
    {
        try
        {
            notify();
        }
        catch (Exception ex)
        {
            LogFailure(ex);
        }
    }

    private void LogFailure(Exception ex)
        => _logger.LogWarning(ex, "Couldn't tell Copilot Workspace tabs about a change");
}
