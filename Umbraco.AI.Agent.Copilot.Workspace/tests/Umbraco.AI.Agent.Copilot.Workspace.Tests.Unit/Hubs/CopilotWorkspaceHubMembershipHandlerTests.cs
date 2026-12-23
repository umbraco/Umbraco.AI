using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceHubMembershipHandlerTests
{
    private readonly FakeAccess _access = new();
    private readonly CopilotWorkspaceHubMembers _members;
    private readonly CopilotWorkspaceHubMembershipHandler _handler;
    private readonly Guid _chat = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private bool _isMember = true;

    public CopilotWorkspaceHubMembershipHandlerTests()
    {
        _access.Read = () => _isMember;
        _members = new CopilotWorkspaceHubMembers(_access, new ManualClock());
        _handler = new CopilotWorkspaceHubMembershipHandler(_members);
    }

    private Task<bool?> AskAsync() => _members.IsMemberAsync(_chat, _user, CancellationToken.None);

    public static TheoryData<string> Changes => ["conversation members", "project members", "conversation deleted", "project deleted"];

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task ALossOfAccessIsSeenAtOnce(string change)
    {
        await AskAsync();
        _isMember = false;

        switch (change)
        {
            case "conversation members":
                _handler.Handle(new AIConversationMembersChangedNotification(_chat, [_user], new EventMessages()));
                break;
            case "project members":
                _handler.Handle(new AIProjectMembersChangedNotification(Guid.NewGuid(), [_user], new EventMessages()));
                break;
            case "conversation deleted":
                _handler.Handle(new AIConversationDeletedNotification(_chat, new EventMessages()));
                break;
            default:
                _handler.Handle(new AIProjectDeletedNotification(Guid.NewGuid(), new EventMessages()));
                break;
        }

        (await AskAsync()).ShouldBe(false);
    }

    // What was being read when access changed may be old, so it is read again and not kept.
    [Fact]
    public async Task AnAnswerReadWhileAccessChangedIsReadAgain()
    {
        var reads = 0;
        _access.Read = () =>
        {
            if (reads++ > 0)
            {
                return false;
            }

            _members.Invalidate();
            return true;
        };

        (await AskAsync()).ShouldBe(false);
    }

    [Fact]
    public async Task AccessThatKeepsChangingWhileReadIsNotDecided()
    {
        _access.Read = () =>
        {
            _members.Invalidate();
            return true;
        };

        (await AskAsync()).ShouldBeNull();
    }

    private sealed class FakeAccess : ICopilotWorkspaceHubAccess
    {
        public Func<bool> Read { get; set; } = () => false;

        public Task<IUser?> GetHubUserAsync(Guid userKey) => Task.FromResult<IUser?>(null);

        public Task<IUser?> GetChatMemberAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken)
            => Task.FromResult(Read() ? Mock.Of<IUser>() : null);
    }
}
