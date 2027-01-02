namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Says whether people other than the one running can write in a conversation. Personal notes are only used in a
/// run where nobody else can. Registered by whatever stores conversations; a host without one has none to ask.
/// </summary>
internal interface IAIConversationAudience
{
    /// <summary>
    /// Whether anyone besides <paramref name="userKey"/> can write in the conversation, or it isn't theirs. An
    /// implementation that can't tell answers <c>true</c>.
    /// </summary>
    Task<bool> OthersCanWriteAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken = default);
}
