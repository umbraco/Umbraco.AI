using Moq;

using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

internal static class TestRunLock
{
    /// <summary>A lock that is always free.</summary>
    public static IAIConversationRunLock Free()
    {
        var runLock = new Mock<IAIConversationRunLock>();
        runLock.Setup(l => l.TryTakeAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AIConversationRunLockResult(Guid.NewGuid(), null));
        return runLock.Object;
    }
}
