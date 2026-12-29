using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Sharing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Hosting;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Conversations;

/// <summary>
/// Reacts to <see cref="AIConversationShareCreatedNotification"/> (published only for a genuinely new
/// share row — see <see cref="IAIConversationShareService.ShareConversationAsync"/>) by emailing the
/// recipient. Lives in <c>Umbraco.AI.Agent.Copilot.Workspace.Core</c> rather than the host-agnostic
/// <c>Umbraco.AI.Agent.Conversations.Core</c>, because building the link needs the Workspace section
/// pathname — knowledge the Conversations assembly deliberately doesn't carry.
/// </summary>
internal sealed class AIConversationShareCreatedNotificationHandler
    : AIShareInviteNotificationHandlerBase, INotificationAsyncHandler<AIConversationShareCreatedNotification>
{
    private const string EmailType = "ShareConversationCreated";

    public AIConversationShareCreatedNotificationHandler(
        IUserService userService,
        IEmailSender emailSender,
        IHostingEnvironment hostingEnvironment,
        IIOHelper ioHelper,
        ILogger<AIConversationShareCreatedNotificationHandler> logger)
        : base(userService, emailSender, hostingEnvironment, ioHelper, logger)
    {
    }

    /// <inheritdoc />
    public Task HandleAsync(AIConversationShareCreatedNotification notification, CancellationToken cancellationToken)
    {
        var share = notification.Share;
        var collaborates = share.ScopeMode == AIConversationShareScopeMode.Collaborative;

        // Subject/body copy is pending product/legal review.
        return SendInviteAsync(new AIShareInvite
        {
            RecipientUserKey = share.SharedWithUserKey,
            SharedByUserKey = share.SharedByUserKey,
            ItemKind = "conversation",
            ItemId = share.ConversationId,
            ItemName = string.IsNullOrWhiteSpace(notification.Conversation.Title)
                ? "Untitled conversation"
                : notification.Conversation.Title,
            EmailType = EmailType,
            SubjectPhrase = collaborates
                ? "invited you to collaborate on a conversation"
                : "shared a conversation with you",
            LeadPhrase = collaborates
                ? "invited you to collaborate on a Copilot conversation"
                : "shared a Copilot conversation with you",
            ButtonLabel = collaborates ? "Open conversation" : "View conversation",
            Footnote = collaborates
                ? "You can send messages and attach context. Anything you send runs with your own permissions. "
                  + "This link only works for your own Umbraco account."
                : "You'll be able to read it — you won't be able to send messages in it. "
                  + "This link only works for your own Umbraco account.",
        });
    }
}
