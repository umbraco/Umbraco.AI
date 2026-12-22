// SPEC R18, R20, R21: agent memory follows the role.
using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Memory;

public class MemoryAccessTests
{
    private static readonly (bool, bool) ReadAndWrite = (true, true);
    private static readonly (bool, bool) ReadOnly = (true, false);
    private static readonly (bool, bool) Nothing = (false, false);

    public class GivenASharedChatOutsideAProject
    {
        private readonly MemoryAccessFixture _fixture = new();

        private Task<(bool, bool)> User()
            => _fixture.WithSection(_fixture.Members.UserKey).AccessAsync(_fixture.ChatSpace, _fixture.Members.UserKey);

        [Fact]
        public async Task TheOwnerReadsAndWrites()
            => (await _fixture.WithSection(_fixture.Members.OwnerKey).AccessAsync(_fixture.ChatSpace, _fixture.Members.OwnerKey))
                .ShouldBe(ReadAndWrite);

        [Fact]
        public async Task ACollaboratorReadsAndWrites()
        {
            _fixture.Members.ChatShared(Mode.Collaborative);
            (await User()).ShouldBe(ReadAndWrite);
        }

        [Fact]
        public async Task ALiveViewerOnlyReads()
        {
            _fixture.Members.ChatShared(Mode.Live);
            (await User()).ShouldBe(ReadOnly);
        }

        [Fact]
        public async Task ASnapshotViewerGetsNothing()
        {
            _fixture.Members.ChatShared(Mode.Snapshot);
            (await User()).ShouldBe(Nothing);
        }

        [Theory]
        [InlineData(Mode.Collaborative)]
        [InlineData(Mode.Live)]
        public async Task ARevokedShareGivesNothing(Mode mode)
        {
            _fixture.Members.ChatShared(mode, revoked: true);
            (await User()).ShouldBe(Nothing);
        }

        [Fact]
        public async Task AnUnknownShareModeGivesNothing()
        {
            _fixture.Members.ChatShared((Mode)99);
            (await User()).ShouldBe(Nothing);
        }

        [Fact]
        public async Task ACollaboratorWithoutTheSectionGetsNothing()
        {
            _fixture.Members.ChatShared(Mode.Collaborative);
            _fixture.WithSection(_fixture.Members.UserKey, hasWorkspaceSection: false);
            (await _fixture.AccessAsync(_fixture.ChatSpace, _fixture.Members.UserKey)).ShouldBe(Nothing);
        }
    }

    public class GivenAChatInASharedProject
    {
        private readonly MemoryAccessFixture _fixture = new();

        public GivenAChatInASharedProject() => _fixture.Members.InProject();

        private Task<(bool, bool)> User()
            => _fixture.WithSection(_fixture.Members.UserKey).AccessAsync(_fixture.ChatSpace, _fixture.Members.UserKey);

        [Fact]
        public async Task AProjectCollaboratorReadsAndWrites()
        {
            _fixture.Members.ProjectShared(Mode.Collaborative);
            (await User()).ShouldBe(ReadAndWrite);
        }

        [Fact]
        public async Task AProjectViewerOnlyReads()
        {
            _fixture.Members.ProjectShared(Mode.Live);
            (await User()).ShouldBe(ReadOnly);
        }

        [Fact]
        public async Task AProjectViewerWithASnapshotChatShareReads()
        {
            _fixture.Members.ChatShared(Mode.Snapshot).ProjectShared(Mode.Live);
            (await User()).ShouldBe(ReadOnly);
        }

        [Fact]
        public async Task ASnapshotViewerWithARemovedProjectShareGetsNothing()
        {
            _fixture.Members.ChatShared(Mode.Snapshot).ProjectShared(Mode.Live, revoked: true);
            (await User()).ShouldBe(Nothing);
        }

        [Fact]
        public async Task TheProjectOwnerReadsAndWritesAnotherPersonsChat()
            => (await _fixture.WithSection(_fixture.Members.ProjectOwnerKey)
                    .AccessAsync(_fixture.ChatSpace, _fixture.Members.ProjectOwnerKey))
                .ShouldBe(ReadAndWrite);
    }

    public class GivenAChatWhoseStarterWasRemovedFromItsProject
    {
        private readonly MemoryAccessFixture _fixture = new MemoryAccessFixture().StarterRemoved();

        [Fact]
        public async Task TheStarterGetsNothing()
            => (await _fixture.WithSection(_fixture.Members.OwnerKey).AccessAsync(_fixture.ChatSpace, _fixture.Members.OwnerKey))
                .ShouldBe(Nothing);

        [Fact]
        public async Task TheStarterKeptAsAProjectViewerOnlyReads()
        {
            _fixture.Members.ProjectShares.Setup(r => r.GetActiveShareAsync(
                    _fixture.Members.ProjectId, _fixture.Members.OwnerKey, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIProjectShare { ScopeMode = Mode.Live });

            (await _fixture.WithSection(_fixture.Members.OwnerKey).AccessAsync(_fixture.ChatSpace, _fixture.Members.OwnerKey))
                .ShouldBe(ReadOnly);
        }

        [Fact]
        public async Task TheProjectOwnerStandingInReadsAndWrites()
            => (await _fixture.WithSection(_fixture.Members.ProjectOwnerKey)
                    .AccessAsync(_fixture.ChatSpace, _fixture.Members.ProjectOwnerKey))
                .ShouldBe(ReadAndWrite);
    }

    public class GivenASharedProject
    {
        private readonly MemoryAccessFixture _fixture = new();

        private Task<(bool, bool)> User()
            => _fixture.WithSection(_fixture.Members.UserKey).AccessAsync(_fixture.ProjectSpace, _fixture.Members.UserKey);

        [Fact]
        public async Task TheOwnerReadsAndWrites()
            => (await _fixture.WithSection(_fixture.Members.ProjectOwnerKey)
                    .AccessAsync(_fixture.ProjectSpace, _fixture.Members.ProjectOwnerKey))
                .ShouldBe(ReadAndWrite);

        [Fact]
        public async Task ACollaboratorReadsAndWrites()
        {
            _fixture.Members.ProjectShared(Mode.Collaborative);
            (await User()).ShouldBe(ReadAndWrite);
        }

        [Fact]
        public async Task AViewerOnlyReads()
        {
            _fixture.Members.ProjectShared(Mode.Live);
            (await User()).ShouldBe(ReadOnly);
        }

        [Theory]
        [InlineData(Mode.Snapshot)]
        [InlineData((Mode)99)]
        public async Task AShareModeAProjectDoesNotHaveGivesNothing(Mode mode)
        {
            _fixture.Members.ProjectShared(mode);
            (await User()).ShouldBe(Nothing);
        }

        [Theory]
        [InlineData(Mode.Collaborative)]
        [InlineData(Mode.Live)]
        public async Task ARemovedMemberGetsNothing(Mode mode)
        {
            _fixture.Members.ProjectShared(mode, revoked: true);
            (await User()).ShouldBe(Nothing);
        }

        [Fact]
        public async Task ACollaboratorWithoutTheSectionGetsNothing()
        {
            _fixture.Members.ProjectShared(Mode.Collaborative);
            _fixture.WithSection(_fixture.Members.UserKey, hasWorkspaceSection: false);
            (await _fixture.AccessAsync(_fixture.ProjectSpace, _fixture.Members.UserKey)).ShouldBe(Nothing);
        }

        [Theory]
        [InlineData(Mode.Collaborative)]
        [InlineData(Mode.Live)]
        [InlineData(Mode.Snapshot)]
        public async Task AMemberOfOneChatOnlyGetsNothing(Mode mode)
        {
            _fixture.Members.InProject().ChatShared(mode);
            (await User()).ShouldBe(Nothing);
        }
    }
}
