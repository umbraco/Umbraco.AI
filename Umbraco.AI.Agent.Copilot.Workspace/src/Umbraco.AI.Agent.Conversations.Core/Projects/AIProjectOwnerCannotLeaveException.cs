namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>Thrown when a project's owner tries to leave it. They hand over to someone else first.</summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, so catch it before the catch that answers 404.</remarks>
internal sealed class AIProjectOwnerCannotLeaveException : InvalidOperationException
{
    public AIProjectOwnerCannotLeaveException(Guid projectId)
        : base($"The owner of project '{projectId}' can't leave it without handing it over.")
    {
    }
}
