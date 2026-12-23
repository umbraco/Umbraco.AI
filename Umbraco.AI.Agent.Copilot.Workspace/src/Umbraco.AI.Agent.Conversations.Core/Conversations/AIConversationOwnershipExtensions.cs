
using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Conversations.Extensions;

/// <summary>
/// Who has the owner's controls on a conversation. Every owner check outside a write goes through here.
/// </summary>
internal static class AIConversationOwnershipExtensions
{
    /// <summary>
    /// Whether the user has the owner's controls: the starter, unless the conversation is in a project they no
    /// longer collaborate on, in which case the project's owner. Outside a project it costs no query.
    /// </summary>
    public static Task<bool> IsOwnerAsync(
        this IAIConversationRepository repository,
        AIConversation conversation,
        Guid userKey,
        CancellationToken cancellationToken = default)
        => conversation.ProjectId is { } projectId
            ? repository.IsProjectConversationOwnerAsync(projectId, conversation.UserKey, userKey, cancellationToken)
            : Task.FromResult(conversation.UserKey == userKey);

    /// <summary>Records on the conversation what the acting user pinned and archived for themselves.</summary>
    public static AIConversation WithUserState(this AIConversation conversation, AIConversationUserState? state)
    {
        conversation.IsPinned = state?.IsPinned == true;
        conversation.IsArchived = conversation.IsArchivedForEveryone || state?.IsArchived == true;
        return conversation;
    }

    /// <summary>Records on the conversation what <paramref name="userKey"/> can do with it.</summary>
    public static AIConversation WithAccessFor(
        this AIConversation conversation,
        Guid userKey,
        AIConversationAccessLevel access)
    {
        conversation.Access = access;
        conversation.IsStandingIn = access == AIConversationAccessLevel.Owner && conversation.UserKey != userKey;
        return conversation;
    }
}
