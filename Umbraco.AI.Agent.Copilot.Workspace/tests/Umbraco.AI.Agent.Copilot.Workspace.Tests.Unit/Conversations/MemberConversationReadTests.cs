using Microsoft.Extensions.AI;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

public class MemberConversationReadTests
{
    public class GivenACollaborator
    {
        private readonly MemberAccessFixture _fixture = new MemberAccessFixture().ChatShared(Mode.Collaborative);

        [Fact]
        public async Task GetsTheChatAsAMember()
            => (await _fixture.Service.GetConversationForMemberAsync(_fixture.ConversationId))
                .ShouldBeSameAs(_fixture.Conversation);

        [Fact]
        public async Task DoesNotGetTheChatAsItsOwner()
            => (await _fixture.Service.GetConversationAsync(_fixture.ConversationId)).ShouldBeNull();

        [Fact]
        public async Task ReadsTheMessages()
        {
            _fixture.Stores(new ChatMessage(ChatRole.User, "Hello"));

            (await _fixture.Service.GetMessagesPagedAsync(_fixture.ConversationId, 0, 10)).Items.Count.ShouldBe(1);
        }

        [Fact]
        public async Task ReadsTheLastUserMessageText()
        {
            _fixture.Conversations
                .Setup(r => r.GetLastUserMessageTextAsync(_fixture.ConversationId, It.IsAny<CancellationToken>()))
                .ReturnsAsync("Hello");

            (await _fixture.Service.GetLastUserMessageTextAsync(_fixture.ConversationId)).ShouldBe("Hello");
        }

        [Fact]
        public async Task ReadsTheLastAssistantAgent()
        {
            var agentId = Guid.NewGuid();
            _fixture.Conversations
                .Setup(r => r.GetLastAssistantAgentIdAsync(_fixture.ConversationId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(agentId);

            (await _fixture.Service.GetLastAssistantAgentIdAsync(_fixture.ConversationId)).ShouldBe(agentId);
        }

        [Fact]
        public async Task DoesNotSeeHeldMemoryText()
        {
            _fixture.StoresAHeldMemory();

            var (items, _) = await _fixture.Service.GetMessagesPagedAsync(_fixture.ConversationId, 0, 10);

            string.Join("\n", items.Select(m => m.ContentJson)).ShouldNotContain(MemberAccessFixture.HeldText);
        }

        [Fact]
        public async Task DoesNotSeeHeldMemoryTextWhenTheCallIsOnAnotherPage()
        {
            _fixture.StoresAHeldMemory();

            var (items, _) = await _fixture.Service.GetMessagesPagedAsync(_fixture.ConversationId, 1, 1);

            items.Single().ContentJson.ShouldNotContain(MemberAccessFixture.HeldText);
        }

        [Fact]
        public async Task GetsTheTotalOfTheWholeChat()
        {
            _fixture.StoresAHeldMemory();

            (await _fixture.Service.GetMessagesPagedAsync(_fixture.ConversationId, 1, 1)).Total.ShouldBe(3);
        }

        [Fact]
        public async Task CannotUpdateTheChat()
            => await Should.ThrowAsync<InvalidOperationException>(() => _fixture.Service.UpdateConversationAsync(
                new AIConversation { Id = _fixture.ConversationId, Title = "Mine now" }));

        [Fact]
        public async Task CannotDeleteTheChat()
            => await Should.ThrowAsync<InvalidOperationException>(
                () => _fixture.Service.DeleteConversationAsync(_fixture.ConversationId));

        [Fact]
        public async Task CannotTruncateTheChat()
            => await Should.ThrowAsync<InvalidOperationException>(
                () => _fixture.Service.TruncateAfterLastUserMessageAsync(_fixture.ConversationId));

        [Fact]
        public async Task CannotShareTheChat()
            => await Should.ThrowAsync<InvalidOperationException>(() => _fixture.ShareService.ShareConversationAsync(
                _fixture.ConversationId, [Guid.NewGuid()], Mode.Live));

        [Fact]
        public async Task CannotListTheShares()
            => await Should.ThrowAsync<InvalidOperationException>(
                () => _fixture.ShareService.GetConversationSharesAsync(_fixture.ConversationId));

        [Fact]
        public async Task CannotRevokeAShare()
            => await Should.ThrowAsync<InvalidOperationException>(
                () => _fixture.ShareService.RevokeConversationShareAsync(_fixture.ConversationId, Guid.NewGuid()));
    }

    public class GivenACollaboratorOnAChatStoredTwice
    {
        private readonly MemberAccessFixture _fixture = new MemberAccessFixture().ChatShared(Mode.Collaborative);

        public GivenACollaboratorOnAChatStoredTwice() => _fixture.StoresARepeatedTurn();

        [Fact]
        public async Task SeesTheRepeatMerged()
            => (await _fixture.Service.GetMessagesPagedAsync(_fixture.ConversationId, 0, 10)).Total.ShouldBe(3);

        [Fact]
        public async Task DoesNotRewriteTheStoredChat()
        {
            await _fixture.Service.GetMessagesPagedAsync(_fixture.ConversationId, 0, 10);

            _fixture.Conversations.Verify(
                r => r.RewriteMessagesAsync(
                    It.IsAny<Guid>(), It.IsAny<IReadOnlyList<AIMessage>>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }

    public class GivenAProjectCollaborator
    {
        private readonly MemberAccessFixture _fixture =
            new MemberAccessFixture().InProject().ProjectShared(Mode.Collaborative);

        [Fact]
        public async Task GetsSomeoneElsesChatAsAMember()
            => (await _fixture.Service.GetConversationForMemberAsync(_fixture.ConversationId))
                .ShouldBeSameAs(_fixture.Conversation);
    }

    public class GivenTheOwner
    {
        private readonly MemberAccessFixture _fixture = new();

        public GivenTheOwner() => _fixture.SignIn(_fixture.OwnerKey);

        [Fact]
        public async Task SeesHeldMemoryTextTheyCanChange()
        {
            _fixture.StoresAHeldMemory();
            _fixture.CanChangeHeldMemory.Add(_fixture.OwnerKey);

            var (items, _) = await _fixture.Service.GetMessagesPagedAsync(_fixture.ConversationId, 0, 10);

            string.Join("\n", items.Select(m => m.ContentJson)).ShouldContain(MemberAccessFixture.HeldText);
        }

        [Fact]
        public async Task SavesTheRepeatedTurnRepair()
        {
            _fixture.StoresARepeatedTurn();

            await _fixture.Service.GetMessagesPagedAsync(_fixture.ConversationId, 0, 10);

            _fixture.Conversations.Verify(
                r => r.RewriteMessagesAsync(
                    _fixture.ConversationId, It.IsAny<IReadOnlyList<AIMessage>>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task GetsTheChatAsAMember()
            => (await _fixture.Service.GetConversationForMemberAsync(_fixture.ConversationId))
                .ShouldBeSameAs(_fixture.Conversation);
    }

    public class GivenAReadOnlyRecipient
    {
        private static MemberAccessFixture Fixture(Mode mode) => new MemberAccessFixture().ChatShared(mode);

        [Theory]
        [InlineData(Mode.Live)]
        [InlineData(Mode.Snapshot)]
        public async Task DoesNotGetTheChatAsAMember(Mode mode)
        {
            var fixture = Fixture(mode);

            (await fixture.Service.GetConversationForMemberAsync(fixture.ConversationId)).ShouldBeNull();
        }

        [Theory]
        [InlineData(Mode.Live)]
        [InlineData(Mode.Snapshot)]
        public async Task CannotReadTheMessages(Mode mode)
        {
            var fixture = Fixture(mode);

            await Should.ThrowAsync<InvalidOperationException>(
                () => fixture.Service.GetMessagesPagedAsync(fixture.ConversationId, 0, 10));
        }

        [Theory]
        [InlineData(Mode.Live)]
        [InlineData(Mode.Snapshot)]
        public async Task CannotReadTheLastUserMessageText(Mode mode)
        {
            var fixture = Fixture(mode);

            await Should.ThrowAsync<InvalidOperationException>(
                () => fixture.Service.GetLastUserMessageTextAsync(fixture.ConversationId));
        }

        [Theory]
        [InlineData(Mode.Live)]
        [InlineData(Mode.Snapshot)]
        public async Task CannotReadTheLastAssistantAgent(Mode mode)
        {
            var fixture = Fixture(mode);

            await Should.ThrowAsync<InvalidOperationException>(
                () => fixture.Service.GetLastAssistantAgentIdAsync(fixture.ConversationId));
        }
    }

    public class GivenARemovedCollaborator
    {
        private readonly MemberAccessFixture _fixture =
            new MemberAccessFixture().ChatShared(Mode.Collaborative, revoked: true);

        [Fact]
        public async Task CannotReadTheMessages()
            => await Should.ThrowAsync<InvalidOperationException>(
                () => _fixture.Service.GetMessagesPagedAsync(_fixture.ConversationId, 0, 10));
    }
}
