using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.Cms.Core.Models.Membership;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Decides who the hub serves. It reads everything again on each call, so it can be asked on every hub
/// call and before every send.
/// </summary>
internal interface ICopilotWorkspaceHubAccess
{
    /// <summary>
    /// Gets a user who may use the hub: they exist, are approved and not locked out, and have the Copilot
    /// Workspace section. Otherwise <c>null</c>.
    /// </summary>
    Task<IUser?> GetHubUserAsync(Guid userKey);

    /// <summary>
    /// Gets a user who may see a chat's live events: a hub user who is its owner or a collaborator.
    /// Otherwise <c>null</c>, also for a chat that doesn't exist. Viewers, Live ones included, get none.
    /// </summary>
    Task<IUser?> GetChatMemberAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken);

    /// <summary>A hub user's access to a chat; <see cref="AIConversationAccessLevel.None"/> for anyone else.</summary>
    Task<AIConversationAccessLevel> GetChatAccessAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken);

    /// <summary>A hub user's access to a project; <see cref="AIConversationAccessLevel.None"/> for anyone else.</summary>
    Task<AIConversationAccessLevel> GetProjectAccessAsync(
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken);

    /// <summary>
    /// A chat in a project as the user's own list would give it, or <c>null</c> when their list doesn't have
    /// it. It doesn't say whether they may be told: ask their access first.
    /// </summary>
    Task<ConversationResponseModel?> GetListedChatAsync(
        Guid conversationId,
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken);

    /// <summary>The tool approval requests in the chat that are still waiting for an answer.</summary>
    Task<IReadOnlyCollection<AIOpenApproval>> GetOpenApprovalsAsync(Guid conversationId, CancellationToken cancellationToken);

    /// <summary>Who the chat could be open to. Ask about each before telling them anything.</summary>
    Task<IReadOnlyCollection<Guid>> GetChatAudienceAsync(Guid conversationId, CancellationToken cancellationToken);

    /// <summary>Who the project could be open to. Ask about each before telling them anything.</summary>
    Task<IReadOnlyCollection<Guid>> GetProjectAudienceAsync(Guid projectId, CancellationToken cancellationToken);
}
