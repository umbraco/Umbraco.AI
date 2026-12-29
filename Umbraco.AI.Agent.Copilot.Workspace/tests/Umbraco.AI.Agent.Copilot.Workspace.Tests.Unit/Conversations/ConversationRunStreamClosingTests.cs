using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Api.Management.Stream;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Models;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

public class ConversationRunStreamClosingTests
{
    [Fact]
    public async Task TheClosingEvent_IsKnownBeforeTheRunLetsItsLockGo()
    {
        var chat = Guid.NewGuid();
        var log = new List<string>();
        var runLock = new Mock<IAIConversationRunLock>();
        runLock.Setup(l => l.ReleaseAsync(chat, It.IsAny<Guid>()))
            .Callback(() => log.Add("release"))
            .Returns(Task.CompletedTask);
        var run = new AIConversationRun(
            chat, Guid.NewGuid(), Mock.Of<IAIConversationRepository>(), runLock.Object,
            TimeSpan.FromMinutes(1), NullLogger.Instance);

        await foreach (var _ in ConversationRunStream.HoldAsync(run, Events(), closingKnown: _ => log.Add("closing")))
        {
        }

        log.ShouldBe(["closing", "release"]);
    }

    private static async IAsyncEnumerable<IAGUIEvent> Events()
    {
        await Task.Yield();
        yield return new RunFinishedEvent { ThreadId = "thread", RunId = "run", Outcome = new AGUIRunOutcomeSuccess() };
    }
}
