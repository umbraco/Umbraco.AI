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
}
