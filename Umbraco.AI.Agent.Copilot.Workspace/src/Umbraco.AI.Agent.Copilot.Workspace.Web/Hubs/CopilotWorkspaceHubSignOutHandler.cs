using System.Globalization;

using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Closes a user's hub connections when they sign out.
/// </summary>
internal sealed class CopilotWorkspaceHubSignOutHandler : INotificationAsyncHandler<UserLogoutSuccessNotification>
{
    private readonly CopilotWorkspaceHubConnections _connections;
    private readonly IUserIdKeyResolver _userIdKeyResolver;
    private readonly ILogger<CopilotWorkspaceHubSignOutHandler> _logger;

    public CopilotWorkspaceHubSignOutHandler(
        CopilotWorkspaceHubConnections connections,
        IUserIdKeyResolver userIdKeyResolver,
        ILogger<CopilotWorkspaceHubSignOutHandler> logger)
    {
        _connections = connections;
        _userIdKeyResolver = userIdKeyResolver;
        _logger = logger;
    }

    public async Task HandleAsync(UserLogoutSuccessNotification notification, CancellationToken cancellationToken)
    {
        try
        {
            if (!int.TryParse(notification.AffectedUserId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var userId))
            {
                return;
            }

            var userKey = await _userIdKeyResolver.TryGetAsync(userId);
            if (userKey.Success)
            {
                _connections.AbortUser(userKey.Result);
            }
        }
        catch (Exception ex)
        {
            // Signing out must not fail because of this.
            _logger.LogWarning(ex, "Couldn't close the Copilot Workspace hub connections on sign-out");
        }
    }
}
