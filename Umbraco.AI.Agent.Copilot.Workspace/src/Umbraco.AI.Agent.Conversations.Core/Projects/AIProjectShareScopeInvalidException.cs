using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>Thrown when a project is shared with a scope mode it can't have, such as Snapshot.</summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, so catch it before the catch that answers 404.</remarks>
internal sealed class AIProjectShareScopeInvalidException : InvalidOperationException
{
    public AIProjectShareScopeInvalidException(AIConversationShareScopeMode scopeMode)
        : base($"A project can't be shared as '{scopeMode}'. Use Live or Collaborative.")
    {
    }
}
