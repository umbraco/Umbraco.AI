using Microsoft.Extensions.DependencyInjection;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceHubAccessTests
{
    private readonly HubFixture _fixture = new();
    private readonly Guid _chat = Guid.NewGuid();

    private CopilotWorkspaceHubAccess Gate()
        => new(
            _fixture.Users.Object,
            new ServiceCollection()
                .AddScoped(_ => _fixture.Access.Object)
                .BuildServiceProvider(validateScopes: true)
                .GetRequiredService<IServiceScopeFactory>());

    private async Task<bool> IsMemberAsync(Guid userKey)
        => await Gate().GetChatMemberAsync(_chat, userKey, CancellationToken.None) is not null;

    [Theory]
    [InlineData(Level.None, false)]
    [InlineData(Level.Viewer, false)]
    [InlineData(Level.Collaborator, true)]
    [InlineData(Level.Owner, true)]
    public async Task MembershipStartsAtCollaborator(Level level, bool expected)
    {
        var user = _fixture.AddUser();
        _fixture.Grant(_chat, user, level);

        (await IsMemberAsync(user)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public async Task AnUnusableUserIsNoMemberEvenAsOwner(bool approved, bool lockedOut, bool section)
    {
        var user = _fixture.AddUser(approved: approved, lockedOut: lockedOut, section: section);
        _fixture.Grant(_chat, user, Level.Owner);

        (await IsMemberAsync(user)).ShouldBeFalse();
    }

    [Fact]
    public async Task AMissingUserIsNoMember()
    {
        var user = Guid.NewGuid();
        _fixture.Grant(_chat, user, Level.Owner);

        (await IsMemberAsync(user)).ShouldBeFalse();
    }

    [Fact]
    public async Task AUsableUserMayUseTheHub()
    {
        var user = _fixture.AddUser();

        (await Gate().GetHubUserAsync(user)).ShouldNotBeNull();
    }

    [Fact]
    public async Task AUserWithoutTheSectionMayNotUseTheHub()
    {
        var user = _fixture.AddUser(section: false);

        (await Gate().GetHubUserAsync(user)).ShouldBeNull();
    }

    // The real access service: a Live share follows the chat over REST, but gets no hub events.
    [Fact]
    public async Task ALiveViewerIsNoMember()
    {
        var chat = new Conversations.MemberAccessFixture()
            .ChatShared(Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode.Live);
        _fixture.Access
            .Setup(a => a.GetConversationAccessAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid _, Guid _, CancellationToken token)
                => chat.Access.GetConversationAccessAsync(chat.ConversationId, chat.UserKey, token));

        (await IsMemberAsync(_fixture.AddUser())).ShouldBeFalse();
    }
}
