namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>What leaving a conversation, or a project, came to.</summary>
internal enum AIConversationLeaveResult
{
    Left,

    /// <summary>The user owns it.</summary>
    IsOwner,

    /// <summary>The user has no active share on it.</summary>
    NotShared,
}
