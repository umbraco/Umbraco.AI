namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>What handing over a conversation, or a project, came to.</summary>
internal enum AIConversationTransferResult
{
    Transferred,

    /// <summary>The acting user no longer owns it, or it's gone.</summary>
    NotOwner,

    /// <summary>The chosen user isn't an active collaborator.</summary>
    NotCollaborator,
}
