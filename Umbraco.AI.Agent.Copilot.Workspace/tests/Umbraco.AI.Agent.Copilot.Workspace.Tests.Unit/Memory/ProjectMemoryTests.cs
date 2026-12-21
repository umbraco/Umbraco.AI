// MEM-14 — Project memory (server side: AC1, AC2, AC8, AC9, AC11)
using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;
using Umbraco.AI.Agent.Core.Memory;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Memory;

// Driven through WorkspaceMemorySpaceResolver with the project, conversation, share and user services
// mocked at their interfaces. That a claimed project space reaches the memory block and the memory API
// is the Agent package's own hook, wired by T23.
public class ProjectMemoryTests
{
    #region Happy path

    public class GivenAProjectWithAMemoryAndANewChatInIt
    {
        private readonly Guid _projectId = Guid.NewGuid();
        private readonly WorkspaceMemoryFixture _fixture = new();

        // AC1
        [Fact]
        public async Task Run_ClaimsTheProjectSpace()
        {
            var space = await _fixture.Resolver.ResolveSpaceAsync(WorkspaceMemoryFixture.Run(projectId: _projectId));

            space.ShouldNotBeNull();
            (space.SpaceType, space.SpaceKey).ShouldBe((WorkspaceMemorySpaceTypes.Project, _projectId));
        }

        // AC1: the project wins over a shared chat inside it
        [Fact]
        public async Task SharedChatInTheProject_StillClaimsTheProjectSpace()
        {
            var conversationId = Guid.NewGuid();
            _fixture.WithConversation(conversationId, Guid.NewGuid(), Guid.NewGuid(), everShared: true);

            var space = await _fixture.Resolver.ResolveSpaceAsync(WorkspaceMemoryFixture.Run(_projectId, conversationId));

            space.ShouldNotBeNull();
            space.SpaceType.ShouldBe(WorkspaceMemorySpaceTypes.Project);
        }

        [Fact]
        public void SpaceTypes_ContainProjectAndConversation()
            => _fixture.Resolver.SpaceTypes.ShouldBe([WorkspaceMemorySpaceTypes.Project, WorkspaceMemorySpaceTypes.Conversation], ignoreOrder: true);

        [Fact]
        public async Task Owner_CanReadAndWrite()
        {
            var owner = Guid.NewGuid();
            _fixture.WithUser(owner).WithProject(_projectId, owner, owner);
            var space = new AIMemorySpace(WorkspaceMemorySpaceTypes.Project, _projectId);

            (await _fixture.Resolver.CanReadSpaceAsync(space, owner)).ShouldBeTrue();
            (await _fixture.Resolver.CanWriteSpaceAsync(space, owner)).ShouldBeTrue();
        }
    }

    #endregion

    #region Sad path

    public class GivenAProjectWithAMemoryAndAPrivateChatOutsideIt
    {
        private readonly WorkspaceMemoryFixture _fixture = new();

        // AC2
        [Fact]
        public async Task Run_DoesNotClaimTheProjectSpace()
        {
            var conversationId = Guid.NewGuid();
            _fixture.WithConversation(conversationId, Guid.NewGuid(), Guid.NewGuid(), everShared: false);

            var space = await _fixture.Resolver.ResolveSpaceAsync(WorkspaceMemoryFixture.Run(conversationId: conversationId));

            space.ShouldBeNull();
        }

        // AC2: a run with no conversation at all passes too
        [Fact]
        public async Task RunWithoutAChatOrProject_Passes()
            => (await _fixture.Resolver.ResolveSpaceAsync(WorkspaceMemoryFixture.Run())).ShouldBeNull();
    }

    public class GivenAProjectOwnedByAnotherUser
    {
        private readonly Guid _projectId = Guid.NewGuid();
        private readonly Guid _signedIn = Guid.NewGuid();
        private readonly WorkspaceMemoryFixture _fixture = new();

        public GivenAProjectOwnedByAnotherUser()
            => _fixture.WithUser(_signedIn).WithProject(_projectId, Guid.NewGuid(), _signedIn);

        // AC8
        [Fact]
        public async Task CanWriteSpace_IsFalse()
            => (await _fixture.Resolver.CanWriteSpaceAsync(new AIMemorySpace(WorkspaceMemorySpaceTypes.Project, _projectId), _signedIn))
                .ShouldBeFalse();
    }

    public class GivenAProjectChatSharedWithAUserOutsideTheProject
    {
        private readonly Guid _projectId = Guid.NewGuid();
        private readonly Guid _recipient = Guid.NewGuid();
        private readonly WorkspaceMemoryFixture _fixture = new();

        public GivenAProjectChatSharedWithAUserOutsideTheProject()
        {
            var conversationId = Guid.NewGuid();
            _fixture.WithUser(_recipient)
                .WithProject(_projectId, Guid.NewGuid(), _recipient)
                .WithConversation(conversationId, Guid.NewGuid(), _recipient)
                .WithShare(conversationId, _recipient, AIConversationShareScopeMode.Live);
        }

        // AC9
        [Fact]
        public async Task CanReadSpace_IsFalse()
            => (await _fixture.Resolver.CanReadSpaceAsync(new AIMemorySpace(WorkspaceMemorySpaceTypes.Project, _projectId), _recipient))
                .ShouldBeFalse();
    }

    public class GivenAProjectOwnerWithoutTheCopilotWorkspaceSection
    {
        private readonly Guid _projectId = Guid.NewGuid();
        private readonly Guid _owner = Guid.NewGuid();
        private readonly WorkspaceMemoryFixture _fixture = new();
        private readonly AIMemorySpace _space;

        public GivenAProjectOwnerWithoutTheCopilotWorkspaceSection()
        {
            _fixture.WithUser(_owner, hasWorkspaceSection: false).WithProject(_projectId, _owner, _owner);
            _space = new AIMemorySpace(WorkspaceMemorySpaceTypes.Project, _projectId);
        }

        // AC11
        [Fact]
        public async Task CanReadSpace_IsFalse()
            => (await _fixture.Resolver.CanReadSpaceAsync(_space, _owner)).ShouldBeFalse();

        // AC11
        [Fact]
        public async Task CanWriteSpace_IsFalse()
            => (await _fixture.Resolver.CanWriteSpaceAsync(_space, _owner)).ShouldBeFalse();
    }

    #endregion
}
