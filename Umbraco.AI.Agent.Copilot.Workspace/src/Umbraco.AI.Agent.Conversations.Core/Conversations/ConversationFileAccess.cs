using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Core.FileStore;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Who can open the files uploaded to a persisted conversation (<c>threadId := conversationId</c>): whoever
/// can read the conversation. A host adds its own rules on top and registers the result as an
/// <see cref="IAIFileThreadAccessProvider"/>.
/// </summary>
internal sealed class ConversationFileAccess
{
    private readonly IAIConversationRepository _repository;
    private readonly IServiceScopeFactory _scopeFactory;

    public ConversationFileAccess(IAIConversationRepository repository, IServiceScopeFactory scopeFactory)
    {
        _repository = repository;
        _scopeFactory = scopeFactory;
    }

    public async Task<AIFileThreadAccess> GetAccessAsync(
        string threadId,
        string fileId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(threadId, out var conversationId)
            || await _repository.GetByIdAsync(conversationId, cancellationToken) is null)
        {
            return AIFileThreadAccess.Unclaimed;
        }

        // The file store is a singleton and the access and share services are scoped.
        using var scope = _scopeFactory.CreateScope();
        var accessService = scope.ServiceProvider.GetRequiredService<IAIConversationAccessService>();

        if (await accessService.CanFollowConversationAsync(conversationId, userKey, cancellationToken))
        {
            return AIFileThreadAccess.Allowed;
        }

        return await accessService.GetConversationAccessAsync(conversationId, userKey, cancellationToken) != AIConversationAccessLevel.None
               && await IsInSnapshotAsync(scope.ServiceProvider, conversationId, fileId, userKey, cancellationToken)
            ? AIFileThreadAccess.Allowed
            : AIFileThreadAccess.Denied;
    }

    // A Snapshot viewer reads up to the cutoff, so only the files those messages hold.
    private async Task<bool> IsInSnapshotAsync(
        IServiceProvider services,
        Guid conversationId,
        string fileId,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        var share = await services.GetRequiredService<IAIConversationShareRepository>()
            .GetActiveShareAsync(conversationId, userKey, cancellationToken);
        var messages = await _repository.GetMessagesAsync(conversationId, cancellationToken);

        return AIConversationShareReadService.ApplyCutoff(messages, AIConversationShareScopeMode.Snapshot, share)
            ?.Any(m => m.ContentJson.Contains($"urn:umbraco-ai-agent-file:{fileId}\"", StringComparison.Ordinal)) == true;
    }
}
