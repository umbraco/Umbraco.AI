using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.Cms.Core.Models.Membership;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceHubMembersTests
{
    private readonly FakeAccess _access = new();
    private readonly CopilotWorkspaceHubMembers _members;
    private readonly Guid _chat = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();

    public CopilotWorkspaceHubMembersTests()
        => _members = new CopilotWorkspaceHubMembers(_access, new ManualClock());

    private Task<bool?> AskAsync() => _members.IsMemberAsync(_chat, _user, CancellationToken.None);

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

        public Task<AIConversationAccessLevel> GetChatAccessAsync(
            Guid conversationId, Guid userKey, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<AIConversationAccessLevel> GetProjectAccessAsync(
            Guid projectId, Guid userKey, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<AIOpenApproval>> GetOpenApprovalsAsync(
            Guid conversationId,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<Guid>> GetChatAudienceAsync(
            Guid conversationId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<Guid>> GetProjectAudienceAsync(
            Guid projectId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ConversationResponseModel?> GetListedChatAsync(
            Guid conversationId, Guid projectId, Guid userKey, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }
}
