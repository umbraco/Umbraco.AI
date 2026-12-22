using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Extensions;

namespace Umbraco.AI.Agent.Conversations.Core.Access;

/// <summary>
/// Default <see cref="IAIConversationAccessService"/>. It reads the repositories directly, so the
/// conversation and project services can depend on it.
/// </summary>
internal sealed class AIConversationAccessService : IAIConversationAccessService
{
    private readonly IAIConversationRepository _conversationRepository;
    private readonly IAIConversationShareRepository _conversationShareRepository;
    private readonly IAIProjectRepository _projectRepository;
    private readonly IAIProjectShareRepository _projectShareRepository;

    public AIConversationAccessService(
        IAIConversationRepository conversationRepository,
        IAIConversationShareRepository conversationShareRepository,
        IAIProjectRepository projectRepository,
        IAIProjectShareRepository projectShareRepository)
    {
        _conversationRepository = conversationRepository;
        _conversationShareRepository = conversationShareRepository;
        _projectRepository = projectRepository;
        _projectShareRepository = projectShareRepository;
    }

    public async Task<AIConversationAccessLevel> GetConversationAccessAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        if (userKey == Guid.Empty
            || await _conversationRepository.GetByIdAsync(conversationId, cancellationToken) is not { } conversation)
        {
            return AIConversationAccessLevel.None;
        }

        // The starter, or the project's owner standing in for them.
        if (await _conversationRepository.IsOwnerAsync(conversation, userKey, cancellationToken))
        {
            return AIConversationAccessLevel.Owner;
        }

        var share = await _conversationShareRepository.GetActiveShareAsync(conversationId, userKey, cancellationToken);
        var level = share is { DateRevoked: null }
            ? share.ScopeMode switch
            {
                AIConversationShareScopeMode.Collaborative => AIConversationAccessLevel.Collaborator,
                AIConversationShareScopeMode.Live or AIConversationShareScopeMode.Snapshot => AIConversationAccessLevel.Viewer,
                _ => AIConversationAccessLevel.None,
            }
            : AIConversationAccessLevel.None;

        if (level == AIConversationAccessLevel.Collaborator || conversation.ProjectId is not { } projectId)
        {
            return level;
        }

        var projectLevel = await GetProjectAccessAsync(projectId, userKey, cancellationToken);

        // Owning the project doesn't make someone the owner of a chat a collaborator started in it.
        if (projectLevel == AIConversationAccessLevel.Owner)
        {
            projectLevel = AIConversationAccessLevel.Collaborator;
        }

        return projectLevel > level ? projectLevel : level;
    }

    public async Task<AIConversationAccessLevel> GetProjectAccessAsync(
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        if (userKey == Guid.Empty
            || await _projectRepository.GetByIdAsync(projectId, cancellationToken) is not { } project)
        {
            return AIConversationAccessLevel.None;
        }

        if (project.UserKey == userKey)
        {
            return AIConversationAccessLevel.Owner;
        }

        var share = await _projectShareRepository.GetActiveShareAsync(projectId, userKey, cancellationToken);

        // A project has no Snapshot share, so such a row grants nothing, like any unknown value.
        return share is { DateRevoked: null }
            ? share.ScopeMode switch
            {
                AIConversationShareScopeMode.Collaborative => AIConversationAccessLevel.Collaborator,
                AIConversationShareScopeMode.Live => AIConversationAccessLevel.Viewer,
                _ => AIConversationAccessLevel.None,
            }
            : AIConversationAccessLevel.None;
    }
}
