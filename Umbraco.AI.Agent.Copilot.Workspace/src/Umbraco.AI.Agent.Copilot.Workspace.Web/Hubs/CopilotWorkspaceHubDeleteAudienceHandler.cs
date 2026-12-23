using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>Who could open something that is about to be deleted.</summary>
/// <param name="Members">Its owner and collaborators.</param>
/// <param name="Everyone">Everyone who could open it, viewers included.</param>
internal sealed record CopilotWorkspaceDeletedAudience(IReadOnlyList<Guid> Members, IReadOnlyList<Guid> Everyone)
{
    private const string StateKey = "Umbraco.AI.CopilotWorkspace.HubAudience";

    public static CopilotWorkspaceDeletedAudience? ReadFrom(IDictionary<string, object?> state)
        => state.TryGetValue(StateKey, out var held) ? held as CopilotWorkspaceDeletedAudience : null;

    public void WriteTo(IDictionary<string, object?> state) => state[StateKey] = this;
}

/// <summary>
/// Notes who to tell about a delete before it happens: a deleted chat or project has no members to read. It
/// never stops the delete.
/// </summary>
internal sealed class CopilotWorkspaceHubDeleteAudienceHandler :
    INotificationAsyncHandler<AIConversationDeletingNotification>,
    INotificationAsyncHandler<AIProjectDeletingNotification>
{
    private readonly CopilotWorkspaceHubConnections _connections;
    private readonly IAIConversationService _conversations;
    private readonly IAIConversationShareService _conversationShares;
    private readonly IAIProjectService _projects;
    private readonly IAIProjectShareService _projectShares;
    private readonly ILogger<CopilotWorkspaceHubDeleteAudienceHandler> _logger;

    public CopilotWorkspaceHubDeleteAudienceHandler(
        CopilotWorkspaceHubConnections connections,
        IAIConversationService conversations,
        IAIConversationShareService conversationShares,
        IAIProjectService projects,
        IAIProjectShareService projectShares,
        ILogger<CopilotWorkspaceHubDeleteAudienceHandler> logger)
    {
        _connections = connections;
        _conversations = conversations;
        _conversationShares = conversationShares;
        _projects = projects;
        _projectShares = projectShares;
        _logger = logger;
    }

    public async Task HandleAsync(AIConversationDeletingNotification notification, CancellationToken cancellationToken)
    {
        // Nobody to tell.
        if (_connections.GetUsers().Count == 0)
        {
            return;
        }

        try
        {
            if (await _conversations.GetConversationForMemberAsync(notification.EntityId, cancellationToken)
                is not { } conversation)
            {
                return;
            }

            var members = new HashSet<Guid>();
            var everyone = new HashSet<Guid>();
            foreach (var share in await _conversationShares.GetConversationSharesAsync(conversation.Id, cancellationToken))
            {
                Add(share.SharedWithUserKey, share.ScopeMode, members, everyone);
            }

            if (conversation.ProjectId is { } projectId)
            {
                // Its starter is in there only while they take part in the project.
                await AddProjectAsync(projectId, members, everyone, cancellationToken);
            }
            else
            {
                members.Add(conversation.UserKey);
                everyone.Add(conversation.UserKey);
            }

            new CopilotWorkspaceDeletedAudience([.. members], [.. everyone]).WriteTo(notification.State);
        }
        catch (Exception ex)
        {
            LogFailure(ex, notification.EntityId);
        }
    }

    public async Task HandleAsync(AIProjectDeletingNotification notification, CancellationToken cancellationToken)
    {
        if (_connections.GetUsers().Count == 0)
        {
            return;
        }

        try
        {
            var members = new HashSet<Guid>();
            var everyone = new HashSet<Guid>();
            await AddProjectAsync(notification.EntityId, members, everyone, cancellationToken);
            new CopilotWorkspaceDeletedAudience([.. members], [.. everyone]).WriteTo(notification.State);
        }
        catch (Exception ex)
        {
            LogFailure(ex, notification.EntityId);
        }
    }

    private static void Add(Guid userKey, AIConversationShareScopeMode mode, HashSet<Guid> members, HashSet<Guid> everyone)
    {
        everyone.Add(userKey);
        if (mode == AIConversationShareScopeMode.Collaborative)
        {
            members.Add(userKey);
        }
    }

    private async Task AddProjectAsync(
        Guid projectId,
        HashSet<Guid> members,
        HashSet<Guid> everyone,
        CancellationToken cancellationToken)
    {
        if (await _projects.GetProjectForReaderAsync(projectId, cancellationToken) is not { } project)
        {
            return;
        }

        members.Add(project.UserKey);
        everyone.Add(project.UserKey);

        // A project's Viewer can't list its shares, and can't delete anything in it either.
        foreach (var share in await _projectShares.GetProjectSharesAsync(projectId, cancellationToken))
        {
            Add(share.SharedWithUserKey, share.ScopeMode, members, everyone);
        }
    }

    private void LogFailure(Exception ex, Guid entityId)
        => _logger.LogWarning(ex, "Couldn't read who to tell about the delete of {EntityId}", entityId);
}
