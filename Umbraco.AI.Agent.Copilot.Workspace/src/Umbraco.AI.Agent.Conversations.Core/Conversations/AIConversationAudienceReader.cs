using Umbraco.AI.Agent.Conversations.Core.Projects;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Reads who a conversation or project could be open to, for telling them about it outside a request of
/// theirs. It is a short list to check, not a grant: what each of them may see is still asked per user.
/// </summary>
internal sealed class AIConversationAudienceReader
{
    private readonly IAIConversationRepository _conversations;
    private readonly IAIConversationShareRepository _conversationShares;
    private readonly IAIProjectRepository _projects;
    private readonly IAIProjectShareRepository _projectShares;

    public AIConversationAudienceReader(
        IAIConversationRepository conversations,
        IAIConversationShareRepository conversationShares,
        IAIProjectRepository projects,
        IAIProjectShareRepository projectShares)
    {
        _conversations = conversations;
        _conversationShares = conversationShares;
        _projects = projects;
        _projectShares = projectShares;
    }

    /// <summary>
    /// The conversation's starter, those it is shared with, and those of its project.
    /// </summary>
    public async Task<IReadOnlyCollection<Guid>> GetForConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        if (await _conversations.GetByIdAsync(conversationId, cancellationToken) is not { } conversation)
        {
            return [];
        }

        var audience = new HashSet<Guid> { conversation.UserKey };
        foreach (var share in await _conversationShares.GetActiveByConversationAsync(conversationId, cancellationToken))
        {
            audience.Add(share.SharedWithUserKey);
        }

        if (conversation.ProjectId is { } projectId)
        {
            audience.UnionWith(await GetForProjectAsync(projectId, cancellationToken));
        }

        return audience;
    }

    /// <summary>
    /// The project's owner and those it is shared with.
    /// </summary>
    public async Task<IReadOnlyCollection<Guid>> GetForProjectAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        if (await _projects.GetByIdAsync(projectId, cancellationToken) is not { } project)
        {
            return [];
        }

        var audience = new HashSet<Guid> { project.UserKey };
        foreach (var share in await _projectShares.GetActiveByProjectAsync(projectId, cancellationToken))
        {
            audience.Add(share.SharedWithUserKey);
        }

        return audience;
    }
}
