namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

internal enum AIConversationLeaveResult
{
    Left,

    /// <summary>The user owns the conversation.</summary>
    IsOwner,

    /// <summary>The user has no active share on it.</summary>
    NotShared,
}
