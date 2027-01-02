using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.AGUI.Models;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.ResentTurnFixtures;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// Another member posts between someone's frontend tool call and its result. The client resends that whole
/// turn: the model must get the call once, with its real result, and end on it.
/// </summary>
public class InterleavedToolTurnTests
{
    // Ann asked, the model called a frontend tool; then Ben asked and was answered.
    private static readonly List<AIMessage> Stored = Rows(
        User("ann"),
        Call("a1", "C"),
        Result("t1", ("C", StandIn)),
        User("ben"),
        new ChatMessage(ChatRole.Assistant, "for Ben") { MessageId = "a2" });

    [Fact]
    public async Task TheModel_GetsTheContinuedTurnLast_WithTheCallOnce()
    {
        var rows = Stored.ToList();
        var ann = Guid.NewGuid();
        var repository = new Mock<IAIConversationRepository>();
        repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { UserKey = ann });
        repository.Setup(r => r.GetMessagesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => rows);
        repository.Setup(r => r.RewriteMessagesAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<AIMessage>>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback((Guid _, IReadOnlyList<AIMessage> updates, IReadOnlyList<Guid> _, CancellationToken _) =>
                rows = rows.Select(r => updates.FirstOrDefault(u => u.Id == r.Id) ?? r).ToList());
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        accessor.Setup(x => x.BackOfficeSecurity!.CurrentUser).Returns(Mock.Of<IUser>(u => u.Key == ann));
        var provider = new ConversationChatHistoryProvider(
            repository.Object,
            Mock.Of<IAIFileStore>(),
            Mock.Of<IAIRuntimeContextAccessor>(),
            NullLogger<ConversationChatHistoryProvider>.Instance,
            Repairer(repository.Object),
            accessor.Object,
            Mock.Of<IUserService>(),
            TestRedactor.Create());
        var chatId = Guid.NewGuid();
        var session = new TestSession();
        provider.BindConversation(session, chatId);

        // What Ann's browser sends back once her tool has run, Ben's turn included.
        var request = new AGUIRunRequest
        {
            ThreadId = chatId.ToString(),
            RunId = "run",
            Messages =
            [
                new AGUIMessage { Id = "ann", Role = AGUIMessageRole.User, Content = "Hello" },
                new AGUIMessage { Id = "client-t1", Role = AGUIMessageRole.Tool, ToolCallId = "C", Content = "real" },
                new AGUIMessage { Id = "ben", Role = AGUIMessageRole.User, Content = "Hello" },
                new AGUIMessage { Id = "x", Role = AGUIMessageRole.Assistant, Content = "for Ben" },
            ],
        };
        var (_, turn) = await provider.AcceptFromRequestAsync(chatId, ann, true, request);
        provider.ContinueTurn(session, turn!);
#pragma warning disable MAAI001 // InvokingContext is marked evaluation-only.
        var history = (await provider.InvokingAsync(new ChatHistoryProvider.InvokingContext(Mock.Of<AIAgent>(), session, []))).ToList();
#pragma warning restore MAAI001

        request.Messages.ShouldBeEmpty();
        history.Select(Describe).ShouldBe(["user:ben", "assistant:a2", "user:ann", "call:C", "result:C=real"]);
        rows.Select(r => r.Sequence).ShouldBe([1, 2, 3, 4, 5]);
    }

    private sealed class TestSession : AgentSession;
}
