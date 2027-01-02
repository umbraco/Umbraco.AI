using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Agent.Copilot.Workspace.Core;
using Umbraco.Cms.Core.Mapping;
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

        var level = await ReadAsync(
            access => access.GetConversationAccessAsync(conversationId, userKey, cancellationToken));

        return level >= AIConversationAccessLevel.Collaborator ? user : null;
    }

    public async Task<AIConversationAccessLevel> GetChatAccessAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken)
        => await GetHubUserAsync(userKey) is null
            ? AIConversationAccessLevel.None
            : await ReadAsync(
                access => access.GetConversationAccessAsync(conversationId, userKey, cancellationToken));

    public async Task<AIConversationAccessLevel> GetProjectAccessAsync(
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken)
        => await GetHubUserAsync(userKey) is null
            ? AIConversationAccessLevel.None
            : await ReadAsync(access => access.GetProjectAccessAsync(projectId, userKey, cancellationToken));

    public async Task<ConversationResponseModel?> GetListedChatAsync(
        Guid conversationId,
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var conversation = await scope.ServiceProvider
            .GetRequiredService<AIConversationListReader>()
            .GetAsync(conversationId, projectId, userKey, cancellationToken);

        return conversation is null
            ? null
            : await ConversationResponseModelFactory.MapAsync(
                scope.ServiceProvider.GetRequiredService<IUmbracoMapper>(), _userService, conversation);
    }

    public async Task<IReadOnlyCollection<AIOpenApproval>> GetOpenApprovalsAsync(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider
            .GetRequiredService<IAIConversationRepository>()
            .GetOpenApprovalsAsync(conversationId, cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetChatAudienceAsync(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider
            .GetRequiredService<AIConversationAudienceReader>()
            .GetForConversationAsync(conversationId, cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetProjectAudienceAsync(
        Guid projectId,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider
            .GetRequiredService<AIConversationAudienceReader>()
            .GetForProjectAsync(projectId, cancellationToken);
    }

    // Its own scope: the access service is scoped, and callers may have no request.
    private async Task<AIConversationAccessLevel> ReadAsync(
        Func<IAIConversationAccessService, Task<AIConversationAccessLevel>> read)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<IAIConversationAccessService>());
    }
}
