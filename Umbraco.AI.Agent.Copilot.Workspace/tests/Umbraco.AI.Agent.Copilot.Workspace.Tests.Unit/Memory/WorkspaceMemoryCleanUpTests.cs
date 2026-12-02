// MEM-16 — Memory is cleaned up with what it belongs to (AC4, AC5)
using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Events;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Memory;

// ProjectDeletedMemoryHandler / ConversationDeletedMemoryHandler handling AIProjectDeletedNotification
// and AIConversationDeletedNotification, with IAIMemoryService mocked: the bulk delete by space is the
// whole contract, so a call on exactly the project's or chat's space is what "removes its memories" means.
public class WorkspaceMemoryCleanUpTests
{
    #region Happy path

    public class GivenAProjectWithMemories
    {
        private readonly Mock<IAIMemoryService> _service = new();
        private readonly Guid _projectId = Guid.NewGuid();

        public GivenAProjectWithMemories()
        {
            // Project P has memories; AIProjectDeletedNotification for P is handled.
            var notification = new AIProjectDeletedNotification(_projectId, new EventMessages());
            new ProjectDeletedMemoryHandler(_service.Object).HandleAsync(notification, CancellationToken.None).GetAwaiter().GetResult();
        }

        // AC4
        [Fact]
        public void ProjectDeleted_RemovesItsMemories()
        {
            // When: P's space is read
            // Then: memoriesIn("project", P).ShouldBeEmpty();
            _service.Verify(
                s => s.DeleteMemoriesBySpaceAsync(
                    It.Is<AIMemorySpace>(space => space.SpaceType == "project" && space.SpaceKey == _projectId),
                    It.IsAny<CancellationToken>()),
                Times.Once);
            _service.Invocations.Count.ShouldBe(1);
        }
    }

    public class GivenASharedChatWithMemories
    {
        private readonly Mock<IAIMemoryService> _service = new();
        private readonly Guid _conversationId = Guid.NewGuid();

        public GivenASharedChatWithMemories()
        {
            // Conversation C has memories; AIConversationDeletedNotification for C is handled.
            var notification = new AIConversationDeletedNotification(_conversationId, new EventMessages());
            new ConversationDeletedMemoryHandler(_service.Object).HandleAsync(notification, CancellationToken.None).GetAwaiter().GetResult();
        }

        // AC5
        [Fact]
        public void ConversationDeleted_RemovesItsMemories()
        {
            // When: C's space is read
            // Then: memoriesIn("conversation", C).ShouldBeEmpty();
            _service.Verify(
                s => s.DeleteMemoriesBySpaceAsync(
                    It.Is<AIMemorySpace>(space => space.SpaceType == "conversation" && space.SpaceKey == _conversationId),
                    It.IsAny<CancellationToken>()),
                Times.Once);
            _service.Invocations.Count.ShouldBe(1);
        }
    }

    #endregion
}
