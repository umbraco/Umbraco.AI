using Microsoft.Extensions.AI;

using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>What the sender of a run sent with it.</summary>
internal static class CopilotWorkspaceSentMessages
{
    /// <summary>
    /// Null until the model has answered. The recorder only sees what the guardrails let through, so a
    /// message they block is never returned.
    /// </summary>
    public static IReadOnlyList<CopilotWorkspaceSentMessage>? Of(AIRunRecorder recorder)
        => recorder is { IsBlocked: false, Run: { } run } && recorder.Updates.Count > 0
            ? From(run.RequestMessages)
            : null;

    // An approval or a tool result is not something the person wrote, so it has neither text nor a file.
    public static IReadOnlyList<CopilotWorkspaceSentMessage> From(IEnumerable<ChatMessage> requestMessages)
        => requestMessages
            .Where(m => m.Role == ChatRole.User && m.MessageId is not null)
            .Select(m => new CopilotWorkspaceSentMessage(
                m.MessageId!,
                m.Text,
                m.Contents.OfType<DataContent>().Select(c => c.Name ?? string.Empty).ToList()))
            .Where(m => m.Text.Length > 0 || m.AttachmentNames.Count > 0)
            .ToList();
}
