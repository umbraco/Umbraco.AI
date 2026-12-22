// MEM-15 — Shared chat memory (server side: AC1-AC3, AC6, AC7, AC9, AC10)
using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;
using Umbraco.AI.Agent.Core.Memory;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Memory;

// Driven through WorkspaceMemorySpaceResolver with the project, conversation, share and user services
// mocked at their interfaces. AC1, AC2 also cover IAIConversationShareService.ConversationHasEverBeenSharedAsync (T21).
public class SharedChatMemoryTests
{
    private static AIMemorySpace ConversationSpace(Guid id) => new(WorkspaceMemorySpaceTypes.Conversation, id);

    #region Happy path

    public class GivenAPrivateChatThatHasJustBeenShared
    {
        // AC1
        [Fact]
        public async Task Run_ClaimsTheConversationSpace()
        {
            var conversationId = Guid.NewGuid();
            var fixture = new WorkspaceMemoryFixture().WithConversation(conversationId, Guid.NewGuid(), Guid.NewGuid(), everShared: true);

            var space = await fixture.Resolver.ResolveSpaceAsync(WorkspaceMemoryFixture.Run(conversationId: conversationId));

            space.ShouldNotBeNull();
            (space.SpaceType, space.SpaceKey).ShouldBe((WorkspaceMemorySpaceTypes.Conversation, conversationId));
        }
    }

    public class GivenAChatWhoseStarterLeftItsProject
    {
        private readonly Guid _conversationId = Guid.NewGuid();
        private readonly Guid _starter = Guid.NewGuid();
        private readonly Guid _projectOwner = Guid.NewGuid();
        private readonly WorkspaceMemoryFixture _fixture = new();

        [Fact]
        public async Task TheProjectOwnerStandingIn_CanReadAndWrite()
        {
            _fixture.WithUser(_projectOwner)
                .WithConversation(_conversationId, _starter, _projectOwner)
                .WithOwnerControls(_conversationId, _projectOwner);
            _fixture.Conversations.Setup(s => s.GetConversationAsync(_conversationId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIConversation { Id = _conversationId, UserKey = _starter });

            (await _fixture.Resolver.CanReadSpaceAsync(ConversationSpace(_conversationId), _projectOwner)).ShouldBeTrue();
            (await _fixture.Resolver.CanWriteSpaceAsync(ConversationSpace(_conversationId), _projectOwner)).ShouldBeTrue();
        }
    }

    public class GivenAChatWhoseOnlyShareWasRevoked
    {
        // AC2: "ever shared" counts revoked shares, so the service still answers true
        [Fact]
        public async Task Run_StillClaimsTheConversationSpace()
        {
            var conversationId = Guid.NewGuid();
            var fixture = new WorkspaceMemoryFixture().WithConversation(conversationId, Guid.NewGuid(), Guid.NewGuid(), everShared: true);

            var space = await fixture.Resolver.ResolveSpaceAsync(WorkspaceMemoryFixture.Run(conversationId: conversationId));

            space.ShouldNotBeNull();
            space.SpaceType.ShouldBe(WorkspaceMemorySpaceTypes.Conversation);
        }
    }

    public class GivenALiveSharedChatWithMemoriesReadByARecipient
    {
        // AC6
        [Fact]
        public async Task CanReadSpace_IsTrue_AndCanWriteSpace_IsFalse()
        {
            var conversationId = Guid.NewGuid();
            var recipient = Guid.NewGuid();
            var fixture = new WorkspaceMemoryFixture().WithUser(recipient)
                .WithConversation(conversationId, Guid.NewGuid(), recipient)
                .WithShare(conversationId, recipient, AIConversationShareScopeMode.Live);

            (await fixture.Resolver.CanReadSpaceAsync(ConversationSpace(conversationId), recipient)).ShouldBeTrue();
            (await fixture.Resolver.CanWriteSpaceAsync(ConversationSpace(conversationId), recipient)).ShouldBeFalse(); // AC7
        }

        [Fact]
        public async Task Owner_CanReadAndWrite()
        {
            var conversationId = Guid.NewGuid();
            var owner = Guid.NewGuid();
            var fixture = new WorkspaceMemoryFixture().WithUser(owner).WithConversation(conversationId, owner, owner);

            (await fixture.Resolver.CanReadSpaceAsync(ConversationSpace(conversationId), owner)).ShouldBeTrue();
            (await fixture.Resolver.CanWriteSpaceAsync(ConversationSpace(conversationId), owner)).ShouldBeTrue();
        }
    }

    #endregion

    #region Sad path

    public class GivenAnOwnerWithPrivateMemoriesAndASharedChat
    {
        // AC3: the run claims the conversation space instead of user-agent, so user-agent memories don't load
        [Fact]
        public async Task Run_ClaimsConversationNotUserAgent()
        {
            var conversationId = Guid.NewGuid();
            var fixture = new WorkspaceMemoryFixture().WithConversation(conversationId, Guid.NewGuid(), Guid.NewGuid(), everShared: true);

            var space = await fixture.Resolver.ResolveSpaceAsync(WorkspaceMemoryFixture.Run(conversationId: conversationId));

            space.ShouldNotBeNull();
            space.SpaceType.ShouldNotBe(AIMemorySpaceTypes.UserAgent);
        }
    }

    public class GivenASharedChatWithAMemoryAndARecipient
    {
        // AC7
        [Fact]
        public async Task RecipientCanWriteSpace_IsFalse()
        {
            var conversationId = Guid.NewGuid();
            var recipient = Guid.NewGuid();
            var fixture = new WorkspaceMemoryFixture().WithUser(recipient)
                .WithConversation(conversationId, Guid.NewGuid(), recipient)
                .WithShare(conversationId, recipient, AIConversationShareScopeMode.Live);

            (await fixture.Resolver.CanWriteSpaceAsync(ConversationSpace(conversationId), recipient)).ShouldBeFalse();
        }
    }

    public class GivenAChatSharedAsASnapshotWithMemories
    {
        // AC9
        [Fact]
        public async Task RecipientCanReadSpace_IsFalse()
        {
            var conversationId = Guid.NewGuid();
            var recipient = Guid.NewGuid();
            var fixture = new WorkspaceMemoryFixture().WithUser(recipient)
                .WithConversation(conversationId, Guid.NewGuid(), recipient)
                .WithShare(conversationId, recipient, AIConversationShareScopeMode.Snapshot);

            (await fixture.Resolver.CanReadSpaceAsync(ConversationSpace(conversationId), recipient)).ShouldBeFalse();
        }
    }

    public class GivenAChatWhoseLiveShareWasRevokedWithMemories
    {
        // AC10: a revoked share is no longer returned as an active share
        [Fact]
        public async Task FormerRecipientCanReadSpace_IsFalse()
        {
            var conversationId = Guid.NewGuid();
            var recipient = Guid.NewGuid();
            var fixture = new WorkspaceMemoryFixture().WithUser(recipient)
                .WithConversation(conversationId, Guid.NewGuid(), recipient)
                .WithShare(conversationId, recipient, null);

            (await fixture.Resolver.CanReadSpaceAsync(ConversationSpace(conversationId), recipient)).ShouldBeFalse();
        }

        [Fact]
        public async Task UserWithNoShareOnTheChat_CanReadSpace_IsFalse()
        {
            var conversationId = Guid.NewGuid();
            var shared = Guid.NewGuid();
            var stranger = Guid.NewGuid();
            var fixture = new WorkspaceMemoryFixture().WithUser(stranger)
                .WithConversation(conversationId, Guid.NewGuid(), stranger)
                .WithShare(conversationId, shared, AIConversationShareScopeMode.Live);

            (await fixture.Resolver.CanReadSpaceAsync(ConversationSpace(conversationId), stranger)).ShouldBeFalse();
        }

        [Fact]
        public async Task RecipientWithoutTheWorkspaceSection_CannotReadALiveShare()
        {
            var conversationId = Guid.NewGuid();
            var recipient = Guid.NewGuid();
            var fixture = new WorkspaceMemoryFixture().WithUser(recipient, hasWorkspaceSection: false)
                .WithConversation(conversationId, Guid.NewGuid(), recipient)
                .WithShare(conversationId, recipient, AIConversationShareScopeMode.Live);

            (await fixture.Resolver.CanReadSpaceAsync(ConversationSpace(conversationId), recipient)).ShouldBeFalse();
        }
    }

    #endregion
}
