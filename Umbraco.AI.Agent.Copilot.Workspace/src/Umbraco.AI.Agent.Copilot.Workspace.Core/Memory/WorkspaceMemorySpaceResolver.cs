using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Services;

using AgentConstants = Umbraco.AI.Agent.Core.Constants;

namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;

/// <summary>
/// Claims runs for a project's memory, or for a chat that has ever been shared, and answers who may
/// read or change those spaces. Anything else passes to the built-in user-agent resolver.
/// </summary>
/// <remarks>
/// Access starts with the Copilot Workspace section: a user without it gets nothing. Memory then follows the
/// user's role, asked of <see cref="IAIConversationAccessService"/> by the <c>userKey</c> passed in.
/// A project's memory is read and changed by its owner and collaborators, and read by its viewers. It is
/// checked against the project only, so sharing one of its chats never opens it.
/// A shared chat's memory is read and changed by its owner and collaborators, and read by a viewer who sees
/// the chat as it is now (a Live share or a project viewer). A Snapshot viewer reads nothing.
/// The memory resolver collection is a singleton while the access and share services are scoped, so each
/// call resolves them from a fresh scope instead of holding them.
/// </remarks>
internal sealed class WorkspaceMemorySpaceResolver : IAIMemorySpaceResolver
{
    private static readonly string[] _spaceTypes =
        [WorkspaceMemorySpaceTypes.Project, WorkspaceMemorySpaceTypes.Conversation];

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IUserService _userService;

    public WorkspaceMemorySpaceResolver(IServiceScopeFactory scopeFactory, IUserService userService)
    {
        _scopeFactory = scopeFactory;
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
            && await ConversationHasEverBeenSharedAsync(conversationId, cancellationToken))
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

        using var scope = _scopeFactory.CreateScope();
        var accessService = scope.ServiceProvider.GetRequiredService<IAIConversationAccessService>();

        return space.SpaceType switch
        {
            WorkspaceMemorySpaceTypes.Project => await accessService.GetProjectAccessAsync(space.SpaceKey, userKey, cancellationToken)
                >= AIConversationAccessLevel.Viewer,
            WorkspaceMemorySpaceTypes.Conversation => await accessService.CanFollowConversationAsync(space.SpaceKey, userKey, cancellationToken),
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

        using var scope = _scopeFactory.CreateScope();
        var accessService = scope.ServiceProvider.GetRequiredService<IAIConversationAccessService>();

        return space.SpaceType switch
        {
            WorkspaceMemorySpaceTypes.Project => await accessService.GetProjectAccessAsync(space.SpaceKey, userKey, cancellationToken)
                >= AIConversationAccessLevel.Collaborator,
            WorkspaceMemorySpaceTypes.Conversation => await accessService.GetConversationAccessAsync(space.SpaceKey, userKey, cancellationToken)
                >= AIConversationAccessLevel.Collaborator,
            _ => false,
        };
    }

    private async Task<bool> HasWorkspaceSectionAsync(Guid userKey)
    {
        var user = await _userService.GetAsync(userKey);
        return user?.AllowedSections.Contains(CopilotWorkspaceConstants.Sections.CopilotWorkspace) == true;
    }

    private async Task<bool> ConversationHasEverBeenSharedAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var shareService = scope.ServiceProvider.GetRequiredService<IAIConversationShareService>();
        return await shareService.ConversationHasEverBeenSharedAsync(conversationId, cancellationToken);
    }
}
