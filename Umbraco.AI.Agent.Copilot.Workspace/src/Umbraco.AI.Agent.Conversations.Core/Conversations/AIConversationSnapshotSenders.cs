using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.AGUI.Models;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Names the senders in the messages a run echoes back in <c>MESSAGES_SNAPSHOT</c>. Those are the client's
/// own messages, so whatever names it sent are replaced with what the server knows.
/// </summary>
internal static class AIConversationSnapshotSenders
{
    internal static async Task NameAsync(
        IAIConversationRepository repository,
        IUserService userService,
        Guid conversationId,
        Guid? callerUserKey,
        IAIFileUrlProvider? fileUrlProvider,
        IReadOnlyList<AGUIMessage> messages,
        CancellationToken cancellationToken)
    {
        // Read before the messages, for the same hand-over reason as when a run stores them.
        var ownerUserKey = (await repository.GetByIdAsync(conversationId, cancellationToken))?.UserKey;
        var stored = new AIStoredUserMessages(await repository.GetMessagesAsync(conversationId, cancellationToken));
        var senders = new List<(AGUIMessage Message, Guid? Sender)>();

        foreach (var message in messages)
        {
            message.Name = null;
            if (message.Role != AGUIMessageRole.User)
            {
                continue;
            }

            // A message stored with no sender is from before sharing, so it is the owner's.
            var row = stored.Find(message, fileId => fileUrlProvider?.GetFileUrl(conversationId.ToString(), fileId));
            senders.Add((message, row is null ? callerUserKey : row.SenderUserKey ?? ownerUserKey));
        }

        var names = await AIUserNames.ResolveAsync(userService, senders.Select(s => s.Sender).OfType<Guid>());

        foreach (var (message, sender) in senders)
        {
            if (sender is { } key)
            {
                message.Name = names[key];
            }
        }
    }
}
