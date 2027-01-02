namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>Thrown when a saving-notification handler cancels a change to a project's attachments.</summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, so catch it before the catch that answers 404.</remarks>
internal sealed class AIProjectSaveCancelledException : InvalidOperationException
{
    public AIProjectSaveCancelledException(string reason)
        : base($"Project save cancelled: {reason}")
        => Reason = reason;

    /// <summary>The reasons the cancelling handlers gave, joined into one line.</summary>
    public string Reason { get; }
}
