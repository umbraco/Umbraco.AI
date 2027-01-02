// R24 - Memory text inside tool approval requests and responses is hidden like a plain call
using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.ResentTurnFixtures;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

// A member asks for "remember this about me and delete page 42" in one reply, so the real
// FunctionInvokingChatClient wraps both calls in approval requests.
public class ApprovalMemoryRedactionTests
{
    private const string Secret = "Anna is colour blind";

    private static readonly Guid ConversationId = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Member = Guid.NewGuid();

    private readonly List<AIMessage> _rows = [];
    private readonly Mock<IAIConversationRepository> _repository = new();
    private Guid _signedIn = Member;

    public ApprovalMemoryRedactionTests()
    {
        _repository.Setup(x => x.GetByIdAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = ConversationId, UserKey = Owner });
        _repository.Setup(x => x.GetMessagesAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _rows.ToList());
        _repository.Setup(x => x.AddMessagesAsync(ConversationId, It.IsAny<IReadOnlyList<AIMessage>>(), It.IsAny<CancellationToken>()))
            .Callback((Guid _, IReadOnlyList<AIMessage> added, CancellationToken _) =>
            {
                foreach (var row in added)
                {
                    row.Id = Guid.NewGuid();
                    row.Sequence = _rows.Count + 1;
                    _rows.Add(row);
                }
            })
            .Returns(Task.CompletedTask);
    }

    public enum Outcome
    {
        Pending,
        Approved,
        Denied,
        AutoDeniedByTheOwner,
    }

    private static ChatOptions Tools => new()
    {
        Tools =
        [
            AIFunctionFactory.Create(
                (string text, string layer) => new { status = "saved", memory = new { id = Guid.NewGuid(), text = Secret, spaceType = "user", spaceKey = Member } },
                "remember"),
            new ApprovalRequiredAIFunction(AIFunctionFactory.Create((string id) => "deleted", "delete_umbraco_content")),
        ],
    };

    private IBackOfficeSecurityAccessor Accessor
    {
        get
        {
            var security = new Mock<IBackOfficeSecurity>();
            security.SetupGet(x => x.CurrentUser).Returns(() => Mock.Of<IUser>(u => u.Key == _signedIn));
            return Mock.Of<IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security.Object);
        }
    }

    private ConversationChatHistoryProvider Provider => new(
        _repository.Object,
        Mock.Of<IAIFileStore>(),
        Mock.Of<IAIRuntimeContextAccessor>(),
        NullLogger<ConversationChatHistoryProvider>.Instance,
        Repairer(_repository.Object),
        Accessor,
        Mock.Of<IUserService>(),
        TestRedactor.Create());

    // One run as the signed-in user: stored history, then the new messages, through the real approval client.
    // Returns what the model was given.
    private async Task<string> RunAsync(Guid sender, IList<ChatMessage> messages, bool firstTurn = false)
    {
        _signedIn = sender;
        var provider = Provider;
        var session = new TestSession();
        provider.BindConversation(session, ConversationId);
#pragma warning disable MAAI001 // InvokingContext and InvokedContext are marked evaluation-only.
        var history = (await provider.InvokingAsync(new ChatHistoryProvider.InvokingContext(Mock.Of<AIAgent>(), session, []))).ToList();
        var model = new ScriptedModel(firstTurn);
        using var client = new FunctionInvokingChatClient(model);
        var response = await client.GetStreamingResponseAsync([.. history, .. messages], Tools).ToChatResponseAsync();
        await provider.InvokedAsync(new ChatHistoryProvider.InvokedContext(Mock.Of<AIAgent>(), session, messages, response.Messages));
#pragma warning restore MAAI001
        return model.Input!;
    }

    private async Task ArrangeAsync(Outcome outcome)
    {
        await RunAsync(Member, [new(ChatRole.User, "note it and delete 42") { MessageId = "u1" }], firstTurn: true);

        if (outcome is Outcome.Approved or Outcome.Denied)
        {
            _signedIn = Member;
            var callIds = _rows.SelectMany(r => AIStoredMessageMapper.TryDeserialize(r.ContentJson)!.Contents)
                .OfType<ToolApprovalRequestContent>().Select(r => r.ToolCall.CallId).ToList();
            var requests = await Provider.GetApprovalToolCallsAsync(ConversationId, callIds);
            await RunAsync(Member, [new(ChatRole.User, requests.Values.Select(r => (AIContent)r.CreateResponse(outcome == Outcome.Approved)).ToList())]);
        }
    }

    private async Task<string> OwnerRunsUnrelatedMessageAsync()
    {
        _signedIn = Owner;
        var dangling = await Provider.GetDanglingApprovalRequestsAsync(ConversationId);
        return await RunAsync(
            Owner,
            [
                new(ChatRole.User, "what day is it?") { MessageId = "u2" },
                .. dangling.Select(d => new ChatMessage(ChatRole.User, [d.CreateResponse(false, "auto")])),
            ]);
    }

    private async Task<string> HistoryForAsync(Guid sender)
    {
        _signedIn = sender;
        var provider = Provider;
        var session = new TestSession();
        provider.BindConversation(session, ConversationId);
#pragma warning disable MAAI001 // InvokingContext is marked evaluation-only.
        var history = await provider.InvokingAsync(new ChatHistoryProvider.InvokingContext(Mock.Of<AIAgent>(), session, []));
#pragma warning restore MAAI001
        return JsonSerializer.Serialize(history.ToList(), AIJsonUtilities.DefaultOptions);
    }

    private async Task<string> MessagesReadByAsync(Guid reader)
    {
        _signedIn = reader;
        var access = Mock.Of<IAIConversationAccessService>(a =>
            a.GetConversationAccessAsync(ConversationId, reader, It.IsAny<CancellationToken>())
                == Task.FromResult(reader == Owner ? AIConversationAccessLevel.Owner : AIConversationAccessLevel.Collaborator));
        var service = new AIConversationService(
            _repository.Object, Mock.Of<IAIFileStore>(), Accessor, Mock.Of<IEventAggregator>(), Repairer(_repository.Object), access, TestRedactor.Create(), TestAttachmentGuard.Unused(), TestRunLock.Free(), new Mock<ICoreScopeProvider>().Object);
        var (items, _) = await service.GetMessagesPagedAsync(ConversationId, 0, 100);
        items.ShouldNotBeEmpty();
        return string.Join("\n", items.Select(m => m.ContentJson));
    }

    private async Task<string> SharedViewReadByAsync(Guid reader)
    {
        _signedIn = reader;
        var shares = new Mock<IAIConversationShareRepository>();
        shares.Setup(x => x.GetActiveShareAsync(ConversationId, reader, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversationShare { ConversationId = ConversationId, SharedWithUserKey = reader, ScopeMode = AIConversationShareScopeMode.Live });
        var access = Mock.Of<IAIConversationAccessService>(a =>
            a.GetConversationAccessAsync(ConversationId, reader, It.IsAny<CancellationToken>())
                == Task.FromResult(AIConversationAccessLevel.Viewer));
        var service = new AIConversationShareReadService(shares.Object, _repository.Object, Accessor, TestRedactor.Create(), access);
        var view = await service.GetSharedConversationAsync(ConversationId);
        view!.Value.Messages.ShouldNotBeEmpty();
        return string.Join("\n", view.Value.Messages.Select(m => m.ContentJson));
    }

    [Theory]
    [InlineData(Outcome.Pending)]
    [InlineData(Outcome.Approved)]
    [InlineData(Outcome.Denied)]
    [InlineData(Outcome.AutoDeniedByTheOwner)]
    public async Task TheOwnersMessageRead_DoesNotHoldTheMembersText(Outcome outcome)
    {
        await ArrangeAsync(outcome);
        if (outcome == Outcome.AutoDeniedByTheOwner)
        {
            await OwnerRunsUnrelatedMessageAsync();
        }

        (await MessagesReadByAsync(Owner)).ShouldNotContain(Secret);
    }

    [Theory]
    [InlineData(Outcome.Pending)]
    [InlineData(Outcome.Approved)]
    [InlineData(Outcome.Denied)]
    [InlineData(Outcome.AutoDeniedByTheOwner)]
    public async Task TheSharedView_DoesNotHoldTheMembersText(Outcome outcome)
    {
        await ArrangeAsync(outcome);
        if (outcome == Outcome.AutoDeniedByTheOwner)
        {
            await OwnerRunsUnrelatedMessageAsync();
        }

        (await SharedViewReadByAsync(Guid.NewGuid())).ShouldNotContain(Secret);
    }

    // A pending request is the one a new run can still act on, so it goes through the real approval client.
    [Fact]
    public async Task TheOwnersRunThatAutoDeniesIt_IsNotGivenTheMembersText()
    {
        await ArrangeAsync(Outcome.Pending);

        (await OwnerRunsUnrelatedMessageAsync()).ShouldNotContain(Secret);
    }

    [Theory]
    [InlineData(Outcome.Pending)]
    [InlineData(Outcome.Approved)]
    [InlineData(Outcome.Denied)]
    [InlineData(Outcome.AutoDeniedByTheOwner)]
    public async Task TheStoredHistoryGivenToTheOwnersRun_DoesNotHoldTheMembersText(Outcome outcome)
    {
        await ArrangeAsync(outcome);
        if (outcome == Outcome.AutoDeniedByTheOwner)
        {
            await OwnerRunsUnrelatedMessageAsync();
        }

        (await HistoryForAsync(Owner)).ShouldNotContain(Secret);
    }

    [Theory]
    [InlineData(Outcome.Pending)]
    [InlineData(Outcome.Approved)]
    [InlineData(Outcome.Denied)]
    [InlineData(Outcome.AutoDeniedByTheOwner)]
    public async Task TheMember_StillReadsTheirOwnText(Outcome outcome)
    {
        await ArrangeAsync(outcome);
        if (outcome == Outcome.AutoDeniedByTheOwner)
        {
            await OwnerRunsUnrelatedMessageAsync();
        }

        (await MessagesReadByAsync(Member)).ShouldContain(Secret);
    }

    // Another person's approval, pending or answered, must not stop the chat for the next sender. Through the
    // real agent, with the dangling requests denied the way the run does it.
    [Theory]
    [InlineData(Outcome.Pending)]
    [InlineData(Outcome.Approved)]
    [InlineData(Outcome.Denied)]
    public async Task LaterRunsByAnotherPerson_StillReachTheModel(Outcome outcome)
    {
        var model = new ScriptedModel(callTools: true);
        var agent = new ChatClientAgent(model, new ChatClientAgentOptions { ChatOptions = Tools, ChatHistoryProvider = Provider });

        async Task<string> TurnAsync(Guid sender, string messageId, params ChatMessage[] extra)
        {
            _signedIn = sender;
            var session = await agent.CreateSessionAsync();
            Provider.BindConversation(session, ConversationId);
            var dangling = await Provider.GetDanglingApprovalRequestsAsync(ConversationId);
            var response = await agent.RunStreamingAsync(
                [
                    new ChatMessage(ChatRole.User, "go on") { MessageId = messageId },
                    .. dangling.Select(d => new ChatMessage(ChatRole.User, [d.CreateResponse(false, "auto")])),
                    .. extra,
                ],
                session).ToAgentResponseAsync();
            return response.Text;
        }

        await TurnAsync(Member, "u1");
        if (outcome != Outcome.Pending)
        {
            var requests = await Provider.GetApprovalToolCallsAsync(ConversationId, ["call-remember", "call-delete"]);
            var session = await agent.CreateSessionAsync();
            Provider.BindConversation(session, ConversationId);
            await agent.RunStreamingAsync(
                [new ChatMessage(ChatRole.User, requests.Values.Select(r => (AIContent)r.CreateResponse(outcome == Outcome.Approved)).ToList())],
                session).ToAgentResponseAsync();
        }

        (await TurnAsync(Owner, "u2")).ShouldBe("Done.");
        (await TurnAsync(Member, "u3")).ShouldBe("Done.");
    }

    private sealed class TestSession : AgentSession;

    // The first turn calls both tools; later turns just answer.
    private sealed class ScriptedModel(bool callTools) : IChatClient
    {
        private bool _called;

        public string? Input { get; private set; }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Input ??= JsonSerializer.Serialize(messages.ToList(), AIJsonUtilities.DefaultOptions);
            await Task.CompletedTask;
            if (callTools && !_called)
            {
                _called = true;
                yield return new ChatResponseUpdate(ChatRole.Assistant,
                [
                    new FunctionCallContent("call-remember", "remember", new Dictionary<string, object?> { ["text"] = Secret, ["layer"] = "about_you" }),
                    new FunctionCallContent("call-delete", "delete_umbraco_content", new Dictionary<string, object?> { ["id"] = "42" }),
                ]);
            }
            else
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, "Done.");
            }
        }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
