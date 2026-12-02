using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Services;

using AgentConstants = Umbraco.AI.Agent.Core.Constants;

namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;

/// <summary>
/// Claims runs for a project's memory, or for a chat that has ever been shared, and answers who may
/// read or change those spaces. Anything else passes to the built-in user-agent resolver.
/// </summary>
/// <remarks>
/// Access starts with the Copilot Workspace section: a user without it gets nothing. A project's memory
/// belongs to the project owner alone. A shared chat's memory is read and changed by the chat owner;
/// a recipient with an active Live share may read it, and a Snapshot or revoked share reads nothing.
/// The project and conversation services look up the signed-in user, which is the
/// <c>userKey</c> the memory API passes; the Live-share check is keyed on <c>userKey</c> itself.
/// </remarks>
internal sealed class WorkspaceMemorySpaceResolver : IAIMemorySpaceResolver
{
    private static readonly string[] _spaceTypes =
        [WorkspaceMemorySpaceTypes.Project, WorkspaceMemorySpaceTypes.Conversation];

    private readonly IAIProjectService _projectService;
    private readonly IAIConversationService _conversationService;
    private readonly IAIConversationShareService _shareService;
    private readonly IUserService _userService;

    public WorkspaceMemorySpaceResolver(
        IAIProjectService projectService,
        IAIConversationService conversationService,
        IAIConversationShareService shareService,
        IUserService userService)
    {
        _projectService = projectService;
        _conversationService = conversationService;
        _shareService = shareService;
        _userService = userService;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<string> SpaceTypes => _spaceTypes;

    /// <inheritdoc />
    public async Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default)
    {
        if (context.RuntimeContext.TryGetValue<Guid>(WorkspaceMemoryContextKeys.ProjectId, out var projectId)
            && projectId != Guid.Empty)
        {
            return new AIMemorySpace(WorkspaceMemorySpaceTypes.Project, projectId);
        }

        if (context.RuntimeContext.TryGetValue<Guid>(AgentConstants.ContextKeys.ConversationId, out var conversationId)
            && conversationId != Guid.Empty
            && await _shareService.ConversationHasEverBeenSharedAsync(conversationId, cancellationToken))
        {
            return new AIMemorySpace(WorkspaceMemorySpaceTypes.Conversation, conversationId);
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
    {
        if (!await HasWorkspaceSectionAsync(userKey))
        {
            return false;
        }

        return space.SpaceType switch
        {
            WorkspaceMemorySpaceTypes.Project => await OwnsProjectAsync(space.SpaceKey, userKey, cancellationToken),
            WorkspaceMemorySpaceTypes.Conversation => await OwnsConversationAsync(space.SpaceKey, userKey, cancellationToken)
                || await _shareService.UserHasActiveLiveShareAsync(space.SpaceKey, userKey, cancellationToken),
            _ => false,
        };
    }

    /// <inheritdoc />
    public async Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
    {
        if (!await HasWorkspaceSectionAsync(userKey))
        {
            return false;
        }

        return space.SpaceType switch
        {
            WorkspaceMemorySpaceTypes.Project => await OwnsProjectAsync(space.SpaceKey, userKey, cancellationToken),
            WorkspaceMemorySpaceTypes.Conversation => await OwnsConversationAsync(space.SpaceKey, userKey, cancellationToken),
            _ => false,
        };
    }

    private async Task<bool> HasWorkspaceSectionAsync(Guid userKey)
    {
        var user = await _userService.GetAsync(userKey);
        return user?.AllowedSections.Contains(CopilotWorkspaceConstants.Sections.CopilotWorkspace) == true;
    }

    private async Task<bool> OwnsProjectAsync(Guid projectId, Guid userKey, CancellationToken cancellationToken)
        => await _projectService.GetProjectAsync(projectId, cancellationToken) is { } project && project.UserKey == userKey;

    private async Task<bool> OwnsConversationAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken)
        => await _conversationService.GetConversationAsync(conversationId, cancellationToken) is { } conversation
           && conversation.UserKey == userKey;
}
