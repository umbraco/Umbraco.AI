using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.Cms.Core.Events;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceHubAudienceHandlerTests
{
    private readonly Mock<IAIConversationService> _conversations = new();
    private readonly Mock<IAIConversationShareService> _conversationShares = new();
    private readonly Mock<IAIProjectService> _projects = new();
    private readonly Mock<IAIProjectShareService> _projectShares = new();
    private readonly CopilotWorkspaceHubConnections _connections =
        new(NullLogger<CopilotWorkspaceHubConnections>.Instance);
    private readonly Guid _chat = Guid.NewGuid();
    private readonly Guid _project = Guid.NewGuid();
    private readonly Guid _starter = Guid.NewGuid();
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _collaborator = Guid.NewGuid();
    private readonly Guid _viewer = Guid.NewGuid();
    private readonly Guid _direct = Guid.NewGuid();

    public CopilotWorkspaceHubAudienceHandlerTests()
    {
        _connections.TryAdd("any", Guid.NewGuid(), () => { });
        _conversationShares
            .Setup(s => s.GetConversationSharesAsync(_chat, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AIConversationShare { SharedWithUserKey = _direct, ScopeMode = Mode.Snapshot }]);
        _projects
            .Setup(p => p.GetProjectForReaderAsync(_project, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProject { Id = _project, UserKey = _owner, Name = "Project" });
        _projectShares
            .Setup(s => s.GetProjectSharesAsync(_project, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new AIProjectShare { SharedWithUserKey = _collaborator, ScopeMode = Mode.Collaborative },
                new AIProjectShare { SharedWithUserKey = _viewer, ScopeMode = Mode.Live },
            ]);
    }

    private CopilotWorkspaceHubAudienceHandler Handler => new(
        _connections,
        _conversations.Object,
        _conversationShares.Object,
        _projects.Object,
        _projectShares.Object,
        NullLogger<CopilotWorkspaceHubAudienceHandler>.Instance);

    private void ChatIs(Guid? projectId)
        => _conversations
            .Setup(c => c.GetConversationForMemberAsync(_chat, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = _chat, UserKey = _starter, ProjectId = projectId });

    private async Task<CopilotWorkspaceHubAudience?> ChatAudienceAsync()
    {
        var notification = new AIConversationDeletingNotification(_chat, new EventMessages());
        await Handler.HandleAsync(notification, CancellationToken.None);
        return CopilotWorkspaceHubAudience.ReadFrom(notification.State);
    }

    [Fact]
    public async Task AChatOutsideAProjectIsItsStartersAndItsRecipients()
    {
        ChatIs(null);

        var audience = await ChatAudienceAsync();

        audience!.Members.ShouldBe([_starter]);
        audience.Everyone.ShouldBe([_starter, _direct], ignoreOrder: true);
    }

    // The starter may have left the project, so being the starter alone isn't access.
    [Fact]
    public async Task AChatInAProjectAddsTheProjectsPeople()
    {
        ChatIs(_project);

        var audience = await ChatAudienceAsync();

        audience!.Members.ShouldBe([_owner, _collaborator], ignoreOrder: true);
        audience.Everyone.ShouldBe([_owner, _collaborator, _viewer, _direct], ignoreOrder: true);
    }

    [Fact]
    public async Task AProjectIsItsOwnersAndItsMembers()
    {
        var notification = new AIProjectDeletingNotification(_project, new EventMessages());

        await Handler.HandleAsync(notification, CancellationToken.None);

        var audience = CopilotWorkspaceHubAudience.ReadFrom(notification.State)!;
        audience.Members.ShouldBe([_owner, _collaborator], ignoreOrder: true);
        audience.Everyone.ShouldBe([_owner, _collaborator, _viewer], ignoreOrder: true);
        notification.Cancel.ShouldBeFalse();
    }

    private async Task<CopilotWorkspaceHubAudience?> MoveAudienceAsync(Guid? from, Guid? to)
    {
        ChatIs(from);
        var notification = new AIConversationSavingNotification(
            new AIConversation { Id = _chat, UserKey = _starter, ProjectId = to }, new EventMessages())
        {
            Stored = new AIConversation { Id = _chat, UserKey = _starter, ProjectId = from },
        };
        await Handler.HandleAsync(notification, CancellationToken.None);
        return CopilotWorkspaceHubAudience.ReadFrom(notification.State);
    }

    [Fact]
    public async Task AMoveIntoAProjectNotesWhoCouldOpenTheChatBeforeIt()
    {
        var audience = await MoveAudienceAsync(null, _project);

        audience!.Members.ShouldBe([_starter]);
        audience.Everyone.ShouldBe([_starter, _direct], ignoreOrder: true);
    }

    [Fact]
    public async Task AMoveOutOfAProjectNotesItsPeople()
    {
        var audience = await MoveAudienceAsync(_project, null);

        audience!.Members.ShouldBe([_owner, _collaborator], ignoreOrder: true);
        audience.Everyone.ShouldBe([_owner, _collaborator, _viewer, _direct], ignoreOrder: true);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ASaveThatDoesNotMoveTheChatReadsNothing(bool givesWhatWasStored)
    {
        var notification = new AIConversationSavingNotification(
            new AIConversation { Id = _chat, ProjectId = _project }, new EventMessages())
        {
            Stored = givesWhatWasStored ? new AIConversation { Id = _chat, ProjectId = _project } : null,
        };

        await Handler.HandleAsync(notification, CancellationToken.None);

        CopilotWorkspaceHubAudience.ReadFrom(notification.State).ShouldBeNull();
        _conversationShares.Invocations.ShouldBeEmpty();
        _projects.Invocations.ShouldBeEmpty();
    }

    [Fact]
    public async Task AFailedReadDoesNotStopAMove()
    {
        _conversationShares
            .Setup(s => s.GetConversationSharesAsync(_chat, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException());
        var notification = new AIConversationSavingNotification(
            new AIConversation { Id = _chat, ProjectId = _project }, new EventMessages())
        {
            Stored = new AIConversation { Id = _chat },
        };

        await Handler.HandleAsync(notification, CancellationToken.None);

        notification.Cancel.ShouldBeFalse();
    }

    [Fact]
    public async Task ReadingThatFailsNeitherThrowsNorStopsTheDelete()
    {
        _conversations
            .Setup(c => c.GetConversationForMemberAsync(_chat, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException());
        _projects
            .Setup(p => p.GetProjectForReaderAsync(_project, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException());
        var chat = new AIConversationDeletingNotification(_chat, new EventMessages());
        var project = new AIProjectDeletingNotification(_project, new EventMessages());

        await Handler.HandleAsync(chat, CancellationToken.None);
        await Handler.HandleAsync(project, CancellationToken.None);

        chat.Cancel.ShouldBeFalse();
        project.Cancel.ShouldBeFalse();
    }
}
