using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Copilot.Workspace.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Default <see cref="ICopilotWorkspaceHubAccess"/>.
/// </summary>
internal sealed class CopilotWorkspaceHubAccess : ICopilotWorkspaceHubAccess
{
    private readonly IUserService _userService;
    private readonly IServiceScopeFactory _scopeFactory;

    public CopilotWorkspaceHubAccess(IUserService userService, IServiceScopeFactory scopeFactory)
    {
        _userService = userService;
        _scopeFactory = scopeFactory;
    }

    public async Task<IUser?> GetHubUserAsync(Guid userKey)
    {
        IUser? user = await _userService.GetAsync(userKey);

        return user is { IsApproved: true, IsLockedOut: false }
               && user.AllowedSections.Contains(CopilotWorkspaceConstants.Sections.CopilotWorkspace)
            ? user
            : null;
    }

    public async Task<IUser?> GetChatMemberAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        if (await GetHubUserAsync(userKey) is not { } user)
        {
            return null;
        }

        // Its own scope: the access service is scoped, and callers may have no request.
        await using var scope = _scopeFactory.CreateAsyncScope();
        var level = await scope.ServiceProvider
            .GetRequiredService<IAIConversationAccessService>()
            .GetConversationAccessAsync(conversationId, userKey, cancellationToken);

        return level >= AIConversationAccessLevel.Collaborator ? user : null;
    }
}
