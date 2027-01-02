namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>Thrown when a project can't be deleted because it still holds conversations, anyone's.</summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, so catch it before the catch that answers 404.</remarks>
internal sealed class AIProjectInUseException : InvalidOperationException
{
    public AIProjectInUseException(Guid projectId)
        : base($"Project '{projectId}' is in use by one or more conversations.")
    {
    }
}
