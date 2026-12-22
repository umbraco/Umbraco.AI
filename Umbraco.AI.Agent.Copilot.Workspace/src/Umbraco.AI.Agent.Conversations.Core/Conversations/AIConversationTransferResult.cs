namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

internal enum AIConversationTransferResult
{
    Transferred,

    /// <summary>The acting user no longer owns the conversation, or it's gone.</summary>
    NotOwner,

    /// <summary>The chosen user isn't an active collaborator.</summary>
    NotCollaborator,
}
