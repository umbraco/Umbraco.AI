using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

public class AIConversationAudienceReaderTests
{
    private readonly Guid _chat = Guid.NewGuid();
    private readonly Guid _project = Guid.NewGuid();
    private readonly Guid _starter = Guid.NewGuid();
    private readonly Guid _chatMember = Guid.NewGuid();
    private readonly Guid _projectOwner = Guid.NewGuid();
    private readonly Guid _projectMember = Guid.NewGuid();
    private readonly Mock<IAIConversationRepository> _conversations = new();
    private readonly Mock<IAIConversationShareRepository> _conversationShares = new();
    private readonly Mock<IAIProjectRepository> _projects = new();
    private readonly Mock<IAIProjectShareRepository> _projectShares = new();

    public AIConversationAudienceReaderTests()
    {
        _conversationShares.Setup(r => r.GetActiveByConversationAsync(_chat, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AIConversationShare { ConversationId = _chat, SharedWithUserKey = _chatMember }]);
        _projects.Setup(r => r.GetByIdAsync(_project, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProject { Id = _project, UserKey = _projectOwner, Name = "Project" });
        _projectShares.Setup(r => r.GetActiveByProjectAsync(_project, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AIProjectShare { ProjectId = _project, SharedWithUserKey = _projectMember }]);
    }

    private AIConversationAudienceReader Reader
        => new(_conversations.Object, _conversationShares.Object, _projects.Object, _projectShares.Object);

    private void ChatIsIn(Guid? projectId)
        => _conversations.Setup(r => r.GetByIdAsync(_chat, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = _chat, UserKey = _starter, ProjectId = projectId });

    [Fact]
    public async Task AChatOutsideAProjectIsItsStartersAndThoseItIsSharedWith()
    {
        ChatIsIn(null);

        (await Reader.GetForConversationAsync(_chat)).ShouldBe([_starter, _chatMember], ignoreOrder: true);
    }

    [Fact]
    public async Task AChatInAProjectAddsTheProjectsOwnerAndThoseItIsSharedWith()
    {
        ChatIsIn(_project);

        (await Reader.GetForConversationAsync(_chat))
            .ShouldBe([_starter, _chatMember, _projectOwner, _projectMember], ignoreOrder: true);
    }

    [Fact]
    public async Task AProjectIsItsOwnersAndThoseItIsSharedWith()
        => (await Reader.GetForProjectAsync(_project)).ShouldBe([_projectOwner, _projectMember], ignoreOrder: true);

    [Fact]
    public async Task SomethingThatIsGoneIsNobodys()
    {
        (await Reader.GetForConversationAsync(Guid.NewGuid())).ShouldBeEmpty();
        (await Reader.GetForProjectAsync(Guid.NewGuid())).ShouldBeEmpty();
    }
}
