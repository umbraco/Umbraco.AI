using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;
using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

public class AIConversationAccessServiceTests
{
    private readonly MemberAccessFixture _fixture = new();

    private Task<Level> ChatAccessAsync(Guid? userKey = null)
        => _fixture.Access.GetConversationAccessAsync(_fixture.ConversationId, userKey ?? _fixture.UserKey);

    private Task<Level> ProjectAccessAsync(Guid? userKey = null)
        => _fixture.Access.GetProjectAccessAsync(_fixture.ProjectId, userKey ?? _fixture.UserKey);

    [Fact]
    public async Task ChatOwnerIsOwner()
        => (await ChatAccessAsync(_fixture.OwnerKey)).ShouldBe(Level.Owner);

    [Fact]
    public async Task StrangerHasNoChatAccess()
        => (await ChatAccessAsync()).ShouldBe(Level.None);

    [Fact]
    public async Task MissingChatGivesNone()
    {
        _fixture.ChatShared(Mode.Collaborative);

        (await _fixture.Access.GetConversationAccessAsync(Guid.NewGuid(), _fixture.UserKey)).ShouldBe(Level.None);
    }

    [Fact]
    public async Task EmptyUserKeyGivesNoChatAccess()
    {
        _fixture.Conversation.UserKey = Guid.Empty;

        (await ChatAccessAsync(Guid.Empty)).ShouldBe(Level.None);
    }

    [Theory]
    [InlineData(Mode.Collaborative, Level.Collaborator)]
    [InlineData(Mode.Live, Level.Viewer)]
    [InlineData(Mode.Snapshot, Level.Viewer)]
    [InlineData((Mode)99, Level.None)]
    public async Task ChatShareGivesItsLevel(Mode mode, Level expected)
    {
        _fixture.ChatShared(mode);

        (await ChatAccessAsync()).ShouldBe(expected);
    }

    [Fact]
    public async Task RevokedChatShareGivesNone()
    {
        _fixture.ChatShared(Mode.Collaborative, revoked: true);

        (await ChatAccessAsync()).ShouldBe(Level.None);
    }

    [Theory]
    [InlineData(Mode.Collaborative, Level.Collaborator)]
    [InlineData(Mode.Live, Level.Viewer)]
    [InlineData(Mode.Snapshot, Level.None)]
    [InlineData((Mode)99, Level.None)]
    public async Task ProjectShareReachesItsChats(Mode mode, Level expected)
    {
        _fixture.InProject().ProjectShared(mode);

        (await ChatAccessAsync()).ShouldBe(expected);
    }

    [Fact]
    public async Task ProjectShareDoesNotReachAChatOutsideTheProject()
    {
        _fixture.ProjectShared(Mode.Collaborative);

        (await ChatAccessAsync()).ShouldBe(Level.None);
    }

    [Fact]
    public async Task ProjectOwnerIsACollaboratorOnSomeoneElsesChat()
    {
        _fixture.InProject();

        (await ChatAccessAsync(_fixture.ProjectOwnerKey)).ShouldBe(Level.Collaborator);
    }

    [Fact]
    public async Task RevokedProjectShareGivesNoChatAccess()
    {
        _fixture.InProject().ProjectShared(Mode.Collaborative, revoked: true);

        (await ChatAccessAsync()).ShouldBe(Level.None);
    }

    [Theory]
    [InlineData(Mode.Live, Mode.Collaborative)]
    [InlineData(Mode.Collaborative, Mode.Live)]
    public async Task HighestOfChatAndProjectShareWins(Mode chat, Mode project)
    {
        _fixture.InProject().ChatShared(chat).ProjectShared(project);

        (await ChatAccessAsync()).ShouldBe(Level.Collaborator);
    }

    [Fact]
    public async Task RevokedChatShareKeepsProjectAccess()
    {
        _fixture.InProject().ChatShared(Mode.Collaborative, revoked: true).ProjectShared(Mode.Live);

        (await ChatAccessAsync()).ShouldBe(Level.Viewer);
    }

    [Fact]
    public async Task ProjectOwnerIsOwnerOfTheProject()
        => (await ProjectAccessAsync(_fixture.ProjectOwnerKey)).ShouldBe(Level.Owner);

    [Theory]
    [InlineData(Mode.Collaborative, Level.Collaborator)]
    [InlineData(Mode.Live, Level.Viewer)]
    [InlineData(Mode.Snapshot, Level.None)]
    [InlineData((Mode)99, Level.None)]
    public async Task ProjectShareGivesItsLevel(Mode mode, Level expected)
    {
        _fixture.ProjectShared(mode);

        (await ProjectAccessAsync()).ShouldBe(expected);
    }

    [Fact]
    public async Task RevokedProjectShareGivesNoProjectAccess()
    {
        _fixture.ProjectShared(Mode.Collaborative, revoked: true);

        (await ProjectAccessAsync()).ShouldBe(Level.None);
    }

    [Fact]
    public async Task MissingProjectGivesNone()
    {
        _fixture.ProjectShared(Mode.Collaborative);

        (await _fixture.Access.GetProjectAccessAsync(Guid.NewGuid(), _fixture.UserKey)).ShouldBe(Level.None);
    }
}
