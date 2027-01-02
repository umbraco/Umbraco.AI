using Microsoft.Extensions.Logging;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Projects;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Hosting;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Models.Email;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Projects;

public class AIProjectShareCreatedNotificationHandlerTests
{
    private static readonly Guid OwnerKey = Guid.NewGuid();
    private static readonly Guid RecipientKey = Guid.NewGuid();
    private static readonly Guid ProjectId = Guid.NewGuid();

    private readonly Mock<IUserService> _userService = new();
    private readonly Mock<IEmailSender> _emailSender = new();
    private readonly AIProjectShareCreatedNotificationHandler _handler;
    private EmailMessage? _sent;

    public AIProjectShareCreatedNotificationHandlerTests()
    {
        var hostingEnvironment = new Mock<IHostingEnvironment>();
        hostingEnvironment.Setup(x => x.ApplicationMainUrl).Returns(new Uri("https://my-site.example"));
        var ioHelper = new Mock<IIOHelper>();
        ioHelper.Setup(x => x.ResolveUrl(It.IsAny<string>())).Returns("/umbraco");

        _handler = new AIProjectShareCreatedNotificationHandler(
            _userService.Object,
            _emailSender.Object,
            hostingEnvironment.Object,
            ioHelper.Object,
            Mock.Of<ILogger<AIProjectShareCreatedNotificationHandler>>());

        SetUpUser(RecipientKey, "Anders Andersen", "anders@example.com");
        SetUpUser(OwnerKey, "Sofie Jensen", "sofie@example.com");
        _emailSender
            .Setup(x => x.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<TimeSpan?>()))
            .Callback((EmailMessage m, string _, bool _, TimeSpan? _) => _sent = m)
            .Returns(Task.CompletedTask);
    }

    [Theory]
    [InlineData(AIConversationShareScopeMode.Collaborative, "Sofie Jensen invited you to collaborate on a project")]
    [InlineData(AIConversationShareScopeMode.Live, "Sofie Jensen shared a project with you")]
    public async Task HandleAsync_NewShare_UsesTheSubjectForTheRole(AIConversationShareScopeMode mode, string subject)
    {
        var message = await SendAsync(mode);

        message.Subject.ShouldBe(subject);
    }

    [Theory]
    [InlineData("invited you to collaborate on a Copilot project:")]
    [InlineData("You can read every chat in it, older ones too, start new chats, send messages and attach context.")]
    [InlineData("Anything you send runs with your own permissions.")]
    [InlineData(">Open project</a>")]
    public async Task HandleAsync_CollaborativeShare_SaysWhatACollaboratorCanDo(string text)
    {
        var message = await SendAsync(AIConversationShareScopeMode.Collaborative);

        message.Body!.ShouldContain(text, Case.Sensitive);
    }

    [Theory]
    [InlineData("shared a Copilot project with you:")]
    [InlineData("You can read every chat in it, older ones too. You won't be able to send messages or change anything.")]
    [InlineData(">View project</a>")]
    public async Task HandleAsync_ViewerShare_SaysTheRecipientCanOnlyRead(string text)
    {
        var message = await SendAsync(AIConversationShareScopeMode.Live);

        message.Body!.ShouldContain(text, Case.Sensitive);
    }

    [Theory]
    [InlineData(AIConversationShareScopeMode.Collaborative)]
    [InlineData(AIConversationShareScopeMode.Live)]
    public async Task HandleAsync_NewShare_LinksToTheProject(AIConversationShareScopeMode mode)
    {
        var message = await SendAsync(mode);

        message.Body!.ShouldContain($"href=\"https://my-site.example/umbraco/section/copilot-workspace/project/{ProjectId}\"");
    }

    [Fact]
    public async Task HandleAsync_NewShare_SendsToTheRecipient()
    {
        var message = await SendAsync(AIConversationShareScopeMode.Live);

        message.To.ShouldBe(["anders@example.com"]);
    }

    [Fact]
    public async Task HandleAsync_NameWithMarkup_IsShownAsText()
    {
        var message = await SendAsync(AIConversationShareScopeMode.Live, name: "R&D <b>plan</b>");

        message.Body!.ShouldContain("R&amp;D &lt;b&gt;plan&lt;/b&gt;");
    }

    [Fact]
    public async Task HandleAsync_OwnerNameWithLineBreaks_IsKeptOnOneLineInTheSubject()
    {
        SetUpUser(OwnerKey, "Sofie\r\nJensen", "sofie@example.com");

        var message = await SendAsync(AIConversationShareScopeMode.Live);

        message.Subject.ShouldBe("Sofie Jensen shared a project with you");
    }

    [Fact]
    public async Task HandleAsync_NewShare_SaysNothingAboutWhatIsInTheProject()
    {
        var message = await SendAsync(AIConversationShareScopeMode.Collaborative);

        message.Body!.ShouldNotContain("secret");
        message.Subject!.ShouldNotContain("secret");
    }

    [Fact]
    public async Task HandleAsync_RecipientHasNoEmail_DoesNotSend()
    {
        SetUpUser(RecipientKey, "Anders Andersen", email: null);

        await _handler.HandleAsync(BuildNotification(AIConversationShareScopeMode.Live), CancellationToken.None);

        _emailSender.Invocations.ShouldBeEmpty();
    }

    [Fact]
    public async Task HandleAsync_EmailSenderThrows_DoesNotRethrow()
    {
        _emailSender
            .Setup(x => x.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<TimeSpan?>()))
            .ThrowsAsync(new InvalidOperationException("SMTP is down"));

        await Should.NotThrowAsync(
            () => _handler.HandleAsync(BuildNotification(AIConversationShareScopeMode.Live), CancellationToken.None));

        _emailSender.Invocations.ShouldNotBeEmpty();
    }

    private async Task<EmailMessage> SendAsync(AIConversationShareScopeMode mode, string name = "Spring campaign")
    {
        await _handler.HandleAsync(BuildNotification(mode, name), CancellationToken.None);
        return _sent.ShouldNotBeNull();
    }

    private void SetUpUser(Guid key, string name, string? email)
    {
        var user = new Mock<IUser>();
        user.Setup(x => x.Name).Returns(name);
        user.Setup(x => x.Email).Returns(email!);
        _userService.Setup(x => x.GetAsync(key)).ReturnsAsync(user.Object);
    }

    private static AIProjectShareCreatedNotification BuildNotification(
        AIConversationShareScopeMode mode,
        string name = "Spring campaign")
        => new(
            new AIProjectShare
            {
                ProjectId = ProjectId,
                SharedWithUserKey = RecipientKey,
                SharedByUserKey = OwnerKey,
                ScopeMode = mode,
            },
            new AIProject
            {
                Id = ProjectId,
                UserKey = OwnerKey,
                Name = name,
                Description = "secret description",
                Instructions = "secret instructions",
            },
            new EventMessages());
}
