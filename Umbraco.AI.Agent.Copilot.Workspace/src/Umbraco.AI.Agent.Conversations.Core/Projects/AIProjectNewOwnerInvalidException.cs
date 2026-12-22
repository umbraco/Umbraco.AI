namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>Thrown when the user chosen as a project's new owner isn't an active collaborator on it.</summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, so catch it before the catch that answers 404.</remarks>
internal sealed class AIProjectNewOwnerInvalidException : InvalidOperationException
{
    public AIProjectNewOwnerInvalidException(Guid projectId, Guid userKey)
        : base($"User '{userKey}' is not a collaborator on project '{projectId}'.")
    {
    }
}
