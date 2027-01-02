using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Sharing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Hosting;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Projects;

/// <summary>
/// Reacts to <see cref="AIProjectShareCreatedNotification"/> (published only for a genuinely new share
/// row) by emailing the recipient. The email names the project and its sharer, and nothing in the project.
/// </summary>
internal sealed class AIProjectShareCreatedNotificationHandler
    : AIShareInviteNotificationHandlerBase, INotificationAsyncHandler<AIProjectShareCreatedNotification>
{
    private const string EmailType = "ShareProjectCreated";

    public AIProjectShareCreatedNotificationHandler(
        IUserService userService,
        IEmailSender emailSender,
        IHostingEnvironment hostingEnvironment,
        IIOHelper ioHelper,
        ILogger<AIProjectShareCreatedNotificationHandler> logger)
        : base(userService, emailSender, hostingEnvironment, ioHelper, logger)
    {
    }

    /// <inheritdoc />
    public Task HandleAsync(AIProjectShareCreatedNotification notification, CancellationToken cancellationToken)
    {
        var share = notification.Share;
        var collaborates = share.ScopeMode == AIConversationShareScopeMode.Collaborative;

        // Subject/body copy is pending product/legal review.
        return SendInviteAsync(new AIShareInvite
        {
            RecipientUserKey = share.SharedWithUserKey,
            SharedByUserKey = share.SharedByUserKey,
            ItemKind = "project",
            ItemId = share.ProjectId,
            ItemName = string.IsNullOrWhiteSpace(notification.Project.Name)
                ? "Untitled project"
                : notification.Project.Name,
            EmailType = EmailType,
            SubjectPhrase = collaborates
                ? "invited you to collaborate on a project"
                : "shared a project with you",
            LeadPhrase = collaborates
                ? "invited you to collaborate on a Copilot project"
                : "shared a Copilot project with you",
            ButtonLabel = collaborates ? "Open project" : "View project",
            Footnote = collaborates
                ? "You can read every chat in it, older ones too, start new chats, send messages and attach context. "
                  + "Anything you send runs with your own permissions. This link only works for your own Umbraco account."
                : "You can read every chat in it, older ones too. You won't be able to send messages or change "
                  + "anything. This link only works for your own Umbraco account.",
        });
    }
}
