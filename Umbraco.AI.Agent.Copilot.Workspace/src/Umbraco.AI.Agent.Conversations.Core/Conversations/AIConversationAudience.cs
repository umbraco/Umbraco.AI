using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Core.Memory;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Asks the access service about everyone a chat could be open to: its starter, those it is shared with and those
/// of its project (<see cref="AIConversationAudienceReader"/> lists them, the access service decides for each).
/// Someone who can only view the chat doesn't count.
/// </summary>
internal sealed class AIConversationAudience : IAIConversationAudience
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AIConversationAudience> _logger;

    public AIConversationAudience(IServiceScopeFactory scopeFactory, ILogger<AIConversationAudience> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<bool> OthersCanWriteAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken = default)
    {
        try
        {
            // A scope per call: the access service is scoped, and what asks is a singleton.
            using var scope = _scopeFactory.CreateScope();
            var access = scope.ServiceProvider.GetRequiredService<IAIConversationAccessService>();

            // Also covers a missing chat, which gives no access.
            if (await access.GetConversationAccessAsync(conversationId, userKey, cancellationToken) != AIConversationAccessLevel.Owner)
            {
                return true;
            }

            var audience = scope.ServiceProvider.GetRequiredService<AIConversationAudienceReader>();
            foreach (var other in await audience.GetForConversationAsync(conversationId, cancellationToken))
            {
                if (other != userKey
                    && await access.GetConversationAccessAsync(conversationId, other, cancellationToken) >= AIConversationAccessLevel.Collaborator)
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Conversation {ConversationId}: couldn't tell who can write in it, so it counts as others can.", conversationId);
            return true;
        }
    }
}
