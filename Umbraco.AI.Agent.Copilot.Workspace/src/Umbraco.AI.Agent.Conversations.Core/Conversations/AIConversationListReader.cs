namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Reads one conversation as it would appear in a given user's list, for telling them about it outside a
/// request of theirs.
/// </summary>
internal sealed class AIConversationListReader
{
    private readonly IAIConversationRepository _repository;

    public AIConversationListReader(IAIConversationRepository repository) => _repository = repository;

    /// <summary>
    /// The user's list row for a conversation in a project, or <c>null</c> when their list doesn't have it.
    /// </summary>
    public async Task<AIConversation?> GetAsync(
        Guid conversationId,
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var query = new AIConversationListQuery { ProjectId = projectId, ConversationId = conversationId };
        var (items, _) = await _repository.GetPagedAsync(userKey, 0, 1, query, cancellationToken);
        return items.Count == 0 ? null : items[0];
    }
}
