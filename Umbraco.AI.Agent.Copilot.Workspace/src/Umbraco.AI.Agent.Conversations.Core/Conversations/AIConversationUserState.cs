namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// What one user keeps about one conversation for themselves alone.
/// </summary>
/// <param name="IsPinned">They pinned it.</param>
/// <param name="IsArchived">They archived it for themselves.</param>
internal sealed record AIConversationUserState(bool IsPinned, bool IsArchived);
