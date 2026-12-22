namespace Umbraco.AI.Agent.Conversations.Core.Access;

/// <summary>
/// Thrown when a conversation is put in a project the acting user can't use. A project that doesn't exist
/// gives the same error, so projects can't be probed.
/// </summary>
internal sealed class AIProjectUnavailableException : InvalidOperationException
{
    public AIProjectUnavailableException(Guid projectId)
        : base($"Project '{projectId}' is not available to the acting user.")
    {
    }
}
