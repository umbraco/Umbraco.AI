using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Access;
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
/// belongs to the project owner alone. A shared chat's memory is read and changed by whoever has the chat
/// owner's controls (see <see cref="IAIConversationAccessService"/>);
/// a recipient with an active Live share may read it, and a Snapshot or revoked share reads nothing.
/// The project service looks up the signed-in user, which is the <c>userKey</c> the memory API passes; the
/// chat owner and Live-share checks are keyed on <c>userKey</c> itself.
/// The memory resolver collection is a singleton while those services are scoped, so each call
/// resolves them from a fresh scope instead of holding them.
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

        return space.SpaceType switch
        {
            WorkspaceMemorySpaceTypes.Project => await OwnsProjectAsync(space.SpaceKey, userKey, cancellationToken),
            WorkspaceMemorySpaceTypes.Conversation => await OwnsConversationAsync(space.SpaceKey, userKey, cancellationToken)
                || await UserHasActiveLiveShareAsync(space.SpaceKey, userKey, cancellationToken),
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
    {
        using var scope = _scopeFactory.CreateScope();
        var projectService = scope.ServiceProvider.GetRequiredService<IAIProjectService>();
        return await projectService.GetProjectAsync(projectId, cancellationToken) is { } project && project.UserKey == userKey;
    }

    private async Task<bool> OwnsConversationAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var accessService = scope.ServiceProvider.GetRequiredService<IAIConversationAccessService>();
        return await accessService.GetConversationAccessAsync(conversationId, userKey, cancellationToken)
               >= AIConversationAccessLevel.Owner;
    }

    private async Task<bool> ConversationHasEverBeenSharedAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var shareService = scope.ServiceProvider.GetRequiredService<IAIConversationShareService>();
        return await shareService.ConversationHasEverBeenSharedAsync(conversationId, cancellationToken);
    }

    private async Task<bool> UserHasActiveLiveShareAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var shareService = scope.ServiceProvider.GetRequiredService<IAIConversationShareService>();
        return await shareService.UserHasActiveLiveShareAsync(conversationId, userKey, cancellationToken);
    }
}
