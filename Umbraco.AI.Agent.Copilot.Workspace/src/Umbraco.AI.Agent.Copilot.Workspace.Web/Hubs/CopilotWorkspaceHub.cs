using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Copilot.Workspace.Core.Authorization;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// The live channel between members of a shared chat. Every method checks access again, because a
/// connection outlives the share that let its user in.
/// </summary>
/// <remarks>
/// SignalR applies the class's policies to the negotiate and connect requests only, so they don't
/// protect later calls.
/// </remarks>
[Authorize(Policy = AuthorizationPolicies.BackOfficeAccess)]
[Authorize(Policy = CopilotWorkspaceAuthorizationPolicies.SectionAccessCopilotWorkspace)]
internal sealed class CopilotWorkspaceHub : Hub
{
    /// <summary>The one refusal, the same for a chat that doesn't exist and one the caller can't use.</summary>
    internal const string RefusedMessage = "You don't have access to this chat.";

    /// <summary>The client method that says another member is typing.</summary>
    internal const string TypingEvent = "typing";

    private readonly CopilotWorkspaceHubConnections _connections;
    private readonly ICopilotWorkspaceHubAccess _access;
    private readonly CopilotWorkspaceTypingThrottle _typingThrottle;
    private readonly ILogger<CopilotWorkspaceHub> _logger;

    public CopilotWorkspaceHub(
        CopilotWorkspaceHubConnections connections,
        ICopilotWorkspaceHubAccess access,
        CopilotWorkspaceTypingThrottle typingThrottle,
        ILogger<CopilotWorkspaceHub> logger)
    {
        _connections = connections;
        _access = access;
        _typingThrottle = typingThrottle;
        _logger = logger;
    }

    private Guid? CallerKey => Context.User?.Identity?.GetUserKey();

    public override async Task OnConnectedAsync()
    {
        // Added last: OnDisconnectedAsync doesn't run when this method throws.
        if (CallerKey is not { } userKey
            || await _access.GetHubUserAsync(userKey) is null
            || !_connections.TryAdd(Context.ConnectionId, userKey, Context.Abort))
        {
            Context.Abort();
        }
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _connections.Remove(Context.ConnectionId);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Makes this connection watch a chat, in place of the one it watched before.
    /// </summary>
    public async Task Watch(Guid conversationId)
    {
        if (CallerKey is not { } userKey
            || await _access.GetChatMemberAsync(conversationId, userKey, Context.ConnectionAborted) is null)
        {
            _connections.Unwatch(Context.ConnectionId, conversationId);
            throw new HubException(RefusedMessage);
        }

        _connections.Watch(Context.ConnectionId, conversationId);
    }

    /// <summary>
    /// Stops this connection watching a chat. It only touches the caller's own connection, so it needs no
    /// access check.
    /// </summary>
    public Task Unwatch(Guid conversationId)
    {
        _connections.Unwatch(Context.ConnectionId, conversationId);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Tells the other members watching a chat that the caller is typing in it.
    /// </summary>
    public async Task Typing(Guid conversationId)
    {
        if (CallerKey is not { } userKey)
        {
            throw new HubException(RefusedMessage);
        }

        // Before any database work, so a flood of calls costs nothing.
        if (!_typingThrottle.TryEnter(userKey))
        {
            return;
        }

        IUser sender = await _access.GetChatMemberAsync(conversationId, userKey, Context.ConnectionAborted)
                       ?? throw new HubException(RefusedMessage);

        var message = new CopilotWorkspaceTypingMessage(conversationId, userKey, sender.Name ?? string.Empty);

        foreach (var (recipientKey, connectionIds) in _connections.GetWatchers(conversationId))
        {
            if (recipientKey != userKey)
            {
                await SendTypingAsync(recipientKey, connectionIds, message);
            }
        }
    }

    private async Task SendTypingAsync(
        Guid recipientKey,
        IReadOnlyList<string> connectionIds,
        CopilotWorkspaceTypingMessage message)
    {
        try
        {
            // Checked at send time: they may have lost access since they started watching.
            if (await _access.GetChatMemberAsync(message.ConversationId, recipientKey, CancellationToken.None) is null)
            {
                foreach (var connectionId in connectionIds)
                {
                    _connections.Unwatch(connectionId, message.ConversationId);
                }

                return;
            }

            await Clients.Clients(connectionIds).SendAsync(TypingEvent, message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Couldn't send a typing signal for conversation {ConversationId}",
                message.ConversationId);
        }
    }
}
