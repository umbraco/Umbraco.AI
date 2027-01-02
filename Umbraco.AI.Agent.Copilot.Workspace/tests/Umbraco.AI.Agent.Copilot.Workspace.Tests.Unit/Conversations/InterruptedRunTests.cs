using System.Runtime.CompilerServices;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Api.Management.Stream;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Chat.Middleware;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.Guardrails.Evaluators;
using Umbraco.AI.Core.Guardrails.Middleware;
using Umbraco.AI.Core.Guardrails.Resolvers;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using AgentConstants = Umbraco.AI.Agent.Core.Constants;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// A run that is stopped, dropped or fails keeps what the server produced. The history provider, run lock
/// handling, recorder, stream wrapper, MAF agent and tool loop are real; the model and the store are fakes.
/// </summary>
public class InterruptedRunTests
{
    private static readonly Guid ChatId = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Member = Guid.NewGuid();
    private static readonly Guid AgentId = Guid.NewGuid();

    public enum Ending
    {
        Stop,
        Disconnect,
        Failure,
    }

    [Theory]
    [InlineData(Ending.Stop)]
    [InlineData(Ending.Disconnect)]
    [InlineData(Ending.Failure)]
    public async Task ACutShortReply_KeepsTheMessageTheTextAndTheFinishedCall(Ending ending)
    {
        var chat = new Chat();

        await chat.RunAsync(ending, User("u1", "look it up"), Calls("c1", "lookup"), Says("Found it"));

        chat.Stored.ShouldBe(["user:u1", "call:c1", "result:c1=looked up", "assistant:Found it"]);
    }

    [Theory]
    [InlineData(Ending.Stop)]
    [InlineData(Ending.Disconnect)]
    [InlineData(Ending.Failure)]
    public async Task TheNextRun_SeesTheFinishedToolResult(Ending ending)
    {
        var chat = new Chat();
        await chat.RunAsync(ending, User("u1", "look it up"), Calls("c1", "lookup"));

        await chat.CompleteAsync(User("u2", "and now?"), Says("done"));

        chat.ModelSaw.ShouldBe(["user:u1", "call:c1", "result:c1=looked up", "user:u2"]);
    }

    [Fact]
    public async Task AStreamThatIsDisposedEarly_KeepsWhatItStreamed()
    {
        var chat = new Chat();

        await chat.AbandonAsync(User("u1", "hi"), after: 1, Says("Hel"), Says("lo"));

        chat.Stored.ShouldBe(["user:u1", "assistant:Hel"]);
    }

    [Fact]
    public async Task TheRunIsSaved_BeforeTheLockIsReleased_WithATokenThatIsNotCancelled()
    {
        var chat = new Chat();

        await chat.RunAsync(Ending.Stop, User("u1", "hi"), Says("Hel"));

        chat.Log.ShouldBe(["heartbeat", "save:live", "release"]);
    }

    [Fact]
    public async Task ARunThatFailsBeforeTheModelAnswers_KeepsTheUsersMessage()
    {
        var chat = new Chat();

        await chat.RunAsync(Ending.Failure, User("u1", "hi"));

        chat.Stored.ShouldBe(["user:u1"]);
    }

    [Fact]
    public async Task AnUnfinishedToolCall_GetsAnAbortedResult()
    {
        var chat = new Chat();

        await chat.RunAsync(Ending.Stop, User("u1", "publish"), Calls("c1", "hang"));

        chat.Stored.ShouldBe(["user:u1", "call:c1", "result:c1=Aborted"]);
    }

    [Fact]
    public async Task AFinishedReply_IsStoredOnce()
    {
        var chat = new Chat();

        await chat.CompleteAsync(User("u1", "hi"), Says("Hello"));

        chat.Stored.ShouldBe(["user:u1", "assistant:Hello"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFailureAfterTheReplyWasStored_DoesNotStoreItAgain(bool outputGuardrails)
    {
        var chat = new Chat { OutputGuardrails = outputGuardrails };

        await chat.RunAsync(User("u1", "hi"), failAfterTheReply: true, Says("Hello"));

        chat.Stored.ShouldBe(["user:u1", "assistant:Hello"]);
    }

    [Fact]
    public async Task ARunThatLostItsLock_WritesNothing()
    {
        var chat = new Chat { HoldsLock = false };

        await chat.RunAsync(Ending.Failure, User("u1", "hi"), Says("Hel"));

        chat.Stored.ShouldBeEmpty();
    }

    [Fact]
    public async Task ASaveThatHangs_StillReleasesTheLock()
    {
        var chat = new Chat { SaveHangs = true, SaveTimeout = TimeSpan.FromMilliseconds(100) };

        await chat.RunAsync(Ending.Failure, User("u1", "hi")).WaitAsync(TimeSpan.FromSeconds(10));

        chat.Log.ShouldContain("release");
    }

    [Fact]
    public async Task ASaveThatFails_StillReleasesTheLock()
    {
        var chat = new Chat { SaveThrows = true };

        await chat.RunAsync(Ending.Failure, User("u1", "hi"));

        chat.Log.ShouldContain("release");
    }

    [Fact]
    public async Task HalfAThought_AndBlankText_AreNotKept()
    {
        var chat = new Chat();

        await chat.RunAsync(
            Ending.Stop,
            User("u1", "hi"),
            new Update(new TextReasoningContent("half a thou")),
            new Update(new TextContent("  ")));

        chat.Stored.ShouldBe(["user:u1"]);
    }

    [Fact]
    public async Task ASignedThought_BeforeAToolCall_IsKept()
    {
        var chat = new Chat();

        await chat.RunAsync(
            Ending.Stop,
            User("u1", "hi"),
            new Update(new TextReasoningContent("think") { ProtectedData = "signed" }),
            Calls("c1", "lookup"));

        chat.StoredContents.OfType<TextReasoningContent>().Single().ProtectedData.ShouldBe("signed");
    }

    [Fact]
    public async Task TheRows_AreStampedWithTheSenderAndTheAgent()
    {
        var chat = new Chat();

        await chat.RunAsync(Ending.Stop, User("u1", "hi"), Calls("c1", "lookup"), Says("x"));

        chat.Rows.Single(r => r.Role == "user").SenderUserKey.ShouldBe(Member);
        chat.Rows.Where(r => r.Role == "assistant").ShouldAllBe(r => r.AgentId == AgentId);
        chat.StoredContents.OfType<FunctionCallContent>().Select(AIRunSender.Of).ShouldBe([Member]);
    }

    [Fact]
    public async Task AnApprovalThatWasAskedFor_StaysAnswerable()
    {
        var chat = new Chat();

        await chat.RunAsync(Ending.Disconnect, User("u1", "delete it"), Calls("c1", "delete"));

        chat.StoredContents.OfType<ToolApprovalRequestContent>().Single().ToolCall.CallId.ShouldBe("c1");
        chat.StoredContents.OfType<FunctionResultContent>().ShouldBeEmpty();
    }

    [Fact]
    public async Task AnApprovalAskedByACutShortRun_CanStillBeApproved()
    {
        var chat = new Chat();
        await chat.RunAsync(Ending.Disconnect, User("u1", "delete it"), Calls("c1", "delete"));

        await chat.ApproveAsync(Says("deleted"));

        chat.Deleted.ShouldBe(1);
    }

    // MAF's approval binder keeps what it asked for in the session, and drops an answer to anything else.
    [Fact]
    public async Task AnApprovalAskedByACutShortRun_IsRecordedInTheSendersSessionState()
    {
        var chat = new Chat();

        await chat.RunAsync(Ending.Disconnect, User("u1", "delete it"), Calls("c1", "delete"));

        chat.SessionState.ShouldNotBeNull().ShouldContain("ficc_c1", Case.Sensitive);
    }

    // Stopped before the tool loop reported anything at all.
    [Fact]
    public void AnApprovalAnswerWithNoReportedCall_IsRecordedAsAbortedCall()
    {
        var approval = new ToolApprovalRequestContent("ficc_c1", new FunctionCallContent("c1", "delete"));

        var (_, response) = AICutShortRun.ToHistory(
            [new ChatMessage(ChatRole.User, [approval.CreateResponse(true)])], [], [], keepReplyText: true);

        response.SelectMany(m => m.Contents).Select(c => c switch
        {
            FunctionCallContent call => $"call:{call.CallId}",
            FunctionResultContent result => $"result:{result.CallId}={result.Result}",
            _ => c.GetType().Name,
        }).ShouldBe(["call:c1", "result:c1=Aborted"]);
    }

    [Fact]
    public async Task AnApprovedCallThatWasCutShort_IsAborted_AndNeverRunsAgain()
    {
        var chat = new Chat { DeleteHangs = true };
        await chat.CompleteAsync(User("u1", "delete it"), Calls("c1", "delete"));
        await chat.ApproveAsync(Ending.Stop);
        chat.DeleteHangs = false;

        await chat.CompleteAsync(User("u2", "well?"), Says("done"));

        chat.Deleted.ShouldBe(1);
        chat.ModelSaw.ShouldContain("result:c1=Aborted");
    }

    [Fact]
    public async Task AGuardrailBlockedReply_IsNotSaved()
    {
        var chat = new Chat();

        await chat.RunAsync(User("u1", "hi"), Says("secret"), new Blocked());

        chat.Stored.ShouldBeEmpty();
    }

    [Fact]
    public async Task WithOutputGuardrails_AStoppedReplyKeepsItsToolCallsButNotItsText()
    {
        var chat = new Chat { OutputGuardrails = true };

        await chat.RunAsync(Ending.Stop, User("u1", "hi"), Says("unjudged"), Calls("c1", "lookup"), Says("more"));

        chat.Stored.ShouldBe(["user:u1", "call:c1", "result:c1=looked up"]);
    }

    [Fact]
    public async Task WithInputGuardrails_AMessageTheyMayNotHaveJudged_IsNotSaved()
    {
        var chat = new Chat { InputGuardrails = true };

        await chat.RunAsync(Ending.Stop, User("u1", "hi"));

        chat.Stored.ShouldBeEmpty();
    }

    [Fact]
    public async Task WithInputGuardrails_AMessageTheModelAnswered_IsSaved()
    {
        var chat = new Chat { InputGuardrails = true };

        await chat.RunAsync(Ending.Stop, User("u1", "hi"), Says("Hel"));

        chat.Stored.ShouldBe(["user:u1", "assistant:Hel"]);
    }

    [Fact]
    public async Task TheStoppedMessageSentAgainWithANewOne_IsStoredOnce()
    {
        var chat = new Chat();
        await chat.RunAsync(Ending.Stop, User("u1", "hi"), Says("Hel"));

        var accepted = await chat.AcceptAsync(User("u1", "hi"), User("u2", "again"));

        accepted.ShouldBe((true, "u2"));
    }

    [Fact]
    public async Task AMessageWhoseReplyNeverStarted_CanBeSentAgain()
    {
        var chat = new Chat();
        await chat.RunAsync(Ending.Failure, User("u1", "hi"));

        var accepted = await chat.AcceptAsync(User("u1", "hi"));

        accepted.ShouldBe((true, ""));
    }

    // There is no new input, and the model can't be asked to reply to its own half reply: Redo does that.
    [Fact]
    public async Task TheStoppedMessageSentAgainOnItsOwn_AfterAPartialReply_HasNothingToReplyTo()
    {
        var chat = new Chat();
        await chat.RunAsync(Ending.Stop, User("u1", "hi"), Says("Hel"));

        var accepted = await chat.AcceptAsync(User("u1", "hi"));

        accepted.ShouldBe((false, ""));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheRecorder_IsRegisteredJustOutsideTheGuardrails(bool withGuardrails)
    {
        var services = new ServiceCollection();
        var builder = new Mock<IUmbracoBuilder>();
        builder.SetupGet(b => b.Services).Returns(services);
        var middleware = new AIChatMiddlewareCollectionBuilder();
        builder.Setup(b => b.WithCollectionBuilder<AIChatMiddlewareCollectionBuilder>()).Returns(middleware);
        if (withGuardrails)
        {
            middleware.Append<AIGuardrailChatMiddleware>().Append<AIProfileSystemPromptChatMiddleware>();
        }

        builder.Object.AddUmbracoAIConversationsCore();

        var expected = withGuardrails
            ? new[] { typeof(AIGuardrailChatMiddleware), typeof(AIRunRecorderChatMiddleware), typeof(AIProfileSystemPromptChatMiddleware) }
            : [typeof(AIRunRecorderChatMiddleware)];
        middleware.GetTypes().ShouldBe(expected);
    }

    [Fact]
    public async Task ACallThatFinished_KeepsItsResult_WhenAnotherInTheSameTurnIsCutShort()
    {
        var chat = new Chat();

        await chat.RunAsync(Ending.Stop, User("u1", "both"), Turn(("a", "lookup"), ("b", "hang")));

        chat.Stored.ShouldBe(["user:u1", "call:a", "call:b", "result:a=looked up", "result:b=Aborted"]);
    }

    // The pipeline's own invoker publishes the tool notifications.
    [Fact]
    public async Task NotingFinishedCalls_LeavesThePipelinesToolInvokerInPlace()
    {
        var chat = new Chat();

        await chat.CompleteAsync(User("u1", "go"), Turn(("a", "lookup")), Says("done"));

        chat.Invoked.ShouldBe(["lookup"]);
    }

    // The model must be given the same result as after a finished run.
    [Theory]
    [InlineData("lookup")]
    [InlineData("nothing")]
    [InlineData("record")]
    [InlineData("boom")]
    public async Task AFinishedCallsResult_IsStoredAsAFinishedRunStoresIt(string tool)
    {
        var finished = new Chat();
        await finished.CompleteAsync(User("u1", "go"), Turn(("a", tool)), Says("done"));
        var cutShort = new Chat();

        await cutShort.RunAsync(Ending.Stop, User("u1", "go"), Turn(("a", tool), ("b", "hang")));

        cutShort.ResultJson("a").ShouldBe(finished.ResultJson("a"));
    }

    [Fact]
    public async Task AFinishedMemoryCall_IsStampedWithWhoseRunMadeIt()
    {
        var chat = new Chat();

        await chat.RunAsync(Ending.Stop, User("u1", "go"), Turn(("a", "remember"), ("b", "hang")));

        var result = chat.StoredContents.OfType<FunctionResultContent>().Single(r => r.CallId == "a");
        (result.Result?.ToString(), AIRunSender.Of(result)).ShouldBe(("remembered", Member));
    }

    [Fact]
    public async Task ADeniedCall_WhoseRunDiedEarly_IsStoredAsRejected()
    {
        var finished = new Chat();
        await finished.CompleteAsync(User("u1", "delete it"), Calls("c1", "delete"));
        await finished.DenyAsync(null, Says("ok"));
        var approval = new ToolApprovalRequestContent("ficc_c1", new FunctionCallContent("c1", "delete"));

        var (_, response) = AICutShortRun.ToHistory(
            [new ChatMessage(ChatRole.User, [approval.CreateResponse(false, "no thanks")])], [], [], keepReplyText: true);

        response.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single().Result
            .ShouldBe(finished.StoredContents.OfType<FunctionResultContent>().Single().Result);
        finished.Deleted.ShouldBe(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AfterACutShortRunOfAnAnsweredApproval_TheNextMessageWorks(bool approved)
    {
        var chat = new Chat();
        await chat.CompleteAsync(User("u1", "delete it"), Calls("c1", "delete"));
        await (approved ? chat.ApproveAsync(Ending.Stop, Says("dele")) : chat.DenyAsync(Ending.Stop, Says("o")));

        await chat.CompleteAsync(User("u2", "well?"), Says("done"));

        chat.Error.ShouldBeNull();
        chat.Stored.ShouldContain("assistant:done");
        chat.Deleted.ShouldBe(approved ? 1 : 0);
    }

    private static ParallelCalls Turn(params (string Id, string Tool)[] calls)
        => new(calls.Select(c => (AIContent)new FunctionCallContent(c.Id, c.Tool)).ToArray());

    private static ChatMessage User(string id, string text) => new(ChatRole.User, text) { MessageId = id };

    private static Update Says(string text) => new(new TextContent(text));

    private static Update Calls(string callId, string tool) => new(new FunctionCallContent(callId, tool));

    private abstract record Step;

    private sealed record Update(AIContent Content) : Step;

    private sealed record Blocked : Step;

    // Several tool calls in one model turn.
    private sealed record ParallelCalls(AIContent[] Items) : Step;

    private sealed class Chat
    {
        private readonly List<AIMessage> _rows = [];
        private readonly Mock<IAIConversationRepository> _repository = new();
        private readonly ScriptedModel _model = new();

        public Chat()
        {
            _repository.Setup(r => r.GetByIdAsync(ChatId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIConversation { Id = ChatId, UserKey = Owner });
            // Every request a run closes here is still open.
            _repository.Setup(r => r.CloseApprovalRequestsAsync(ChatId, It.IsAny<IReadOnlyDictionary<string, AIToolApprovalClosure>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Guid _, IReadOnlyDictionary<string, AIToolApprovalClosure> closures, CancellationToken _) =>
                    closures.Keys.ToList());
            _repository.Setup(r => r.GetMessagesAsync(ChatId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => _rows.ToList());
            _repository.Setup(r => r.AddMessagesAsync(ChatId, It.IsAny<IReadOnlyList<AIMessage>>(), It.IsAny<CancellationToken>()))
                .Returns(async (Guid _, IReadOnlyList<AIMessage> added, CancellationToken token) =>
                {
                    if (SaveThrows)
                    {
                        throw new InvalidOperationException("database down");
                    }

                    if (SaveHangs)
                    {
                        await new TaskCompletionSource().Task;
                    }

                    token.ThrowIfCancellationRequested();
                    Log.Add(token.CanBeCanceled && token.IsCancellationRequested ? "save:cancelled" : "save:live");
                    foreach (var row in added)
                    {
                        row.Id = Guid.NewGuid();
                        row.Sequence = _rows.Count + 1;
                        _rows.Add(row);
                    }
                });
        }

        public bool HoldsLock { get; init; } = true;

        public bool SaveHangs { get; init; }

        public bool SaveThrows { get; init; }

        public TimeSpan? SaveTimeout { get; init; }

        public bool InputGuardrails { get; init; }

        public bool OutputGuardrails { get; init; }

        public bool DeleteHangs { get; set; }

        public int Deleted { get; private set; }

        public List<string> Invoked { get; } = [];

        public List<string> Log { get; } = [];

        public IReadOnlyList<AIMessage> Rows => _rows;

        public IEnumerable<AIContent> StoredContents => _rows.SelectMany(r => Read(r).Contents);

        public List<string> Stored => _rows.SelectMany(r => Describe(Read(r))).ToList();

        public string? SessionState => _storedState;

        public List<string> ModelSaw => _model.Saw.SelectMany(Describe).ToList();

        private static ChatMessage Read(AIMessage row) => AIStoredMessageMapper.TryDeserialize(row.ContentJson)!;

        private static IEnumerable<string> Describe(ChatMessage message)
            => message.Contents.Select(c => c switch
            {
                FunctionCallContent call => $"call:{call.CallId}",
                FunctionResultContent result => $"result:{result.CallId}={result.Result}",
                TextContent text => message.Role == ChatRole.User ? $"user:{message.MessageId}" : $"{message.Role}:{text.Text}",
                _ => c.GetType().Name,
            });

        /// <summary>Runs the script to its end, then cuts the run short.</summary>
        public Task RunAsync(Ending ending, ChatMessage message, params Step[] script)
            => RunAsync([message], ending, script);

        /// <summary>Runs the script, after which the reply finishes normally.</summary>
        public Task CompleteAsync(ChatMessage message, params Step[] script)
            => RunAsync([message], null, script);

        public Task RunAsync(ChatMessage message, params Step[] script)
            => RunAsync([message], null, script);

        public Task RunAsync(ChatMessage message, bool failAfterTheReply, params Step[] script)
            => RunAsync([message], null, script, failAfterTheReply: failAfterTheReply);

        public Task AbandonAsync(ChatMessage message, int after, params Step[] script)
            => RunAsync([message], null, script, abandonAfter: after);

        public Exception? Error { get; private set; }

        public string ResultJson(string callId)
            => System.Text.Json.JsonSerializer.Serialize(
                StoredContents.OfType<FunctionResultContent>().Single(r => r.CallId == callId).Result,
                AIJsonUtilities.DefaultOptions);

        public Task DenyAsync(Ending? ending, params Step[] script)
            => AnswerApprovalAsync(false, ending, script);

        public Task ApproveAsync(params Step[] script) => AnswerApprovalAsync(true, null, script);

        public Task ApproveAsync(Ending ending, params Step[] script) => AnswerApprovalAsync(true, ending, script);

        private Task AnswerApprovalAsync(bool approved, Ending? ending, Step[] script)
        {
            var request = StoredContents.OfType<ToolApprovalRequestContent>().Single();
            return RunAsync(
                [new ChatMessage(ChatRole.User, [request.CreateResponse(approved, approved ? null : "no thanks")])],
                ending,
                script);
        }

        public async Task<(bool, string)> AcceptAsync(params ChatMessage[] messages)
        {
            var request = new Umbraco.AI.AGUI.Models.AGUIRunRequest
            {
                ThreadId = ChatId.ToString(),
                RunId = "run",
                Messages = messages.Select(m => new Umbraco.AI.AGUI.Models.AGUIMessage
                {
                    Id = m.MessageId!,
                    Role = Umbraco.AI.AGUI.Models.AGUIMessageRole.User,
                    Content = m.Text,
                }).ToList(),
            };
            var (hasSomething, _) = await Provider().AcceptFromRequestAsync(ChatId, Owner, false, request);
            return (hasSomething, string.Join(",", request.Messages!.Select(m => m.Id)));
        }

        private readonly AIRuntimeContext _context = new([]);

        private ConversationChatHistoryProvider Provider()
        {
            var user = new Mock<IUser>();
            user.Setup(x => x.Key).Returns(Member);
            var security = new Mock<IBackOfficeSecurityAccessor>();
            security.Setup(x => x.BackOfficeSecurity!.CurrentUser).Returns(user.Object);
            var accessor = new Mock<IAIRuntimeContextAccessor>();
            accessor.Setup(x => x.Context).Returns(_context);

            return new ConversationChatHistoryProvider(
                _repository.Object,
                Mock.Of<IAIFileStore>(),
                accessor.Object,
                NullLogger<ConversationChatHistoryProvider>.Instance,
                ResentTurnFixtures.Repairer(_repository.Object),
                security.Object,
                Mock.Of<IUserService>(),
                TestRedactor.Create());
        }

        private async Task RunAsync(
            ChatMessage[] messages,
            Ending? ending,
            Step[] script,
            bool failAfterTheReply = false,
            int? abandonAfter = null)
        {
            _context.SetValue(AgentConstants.ContextKeys.AgentId, AgentId);
            _context.SetValue(AIRunRecorder.ContextKey, null);
            using var request = new CancellationTokenSource();
            _model.Script = new Queue<Step>(script);
            _model.Saw = [];
            _model.AtTheEnd = ending switch
            {
                Ending.Failure => () => throw new InvalidOperationException("model down"),
                Ending.Stop or Ending.Disconnect => () => request.Cancel(),
                _ => null,
            };

            var accessor = new Mock<IAIRuntimeContextAccessor>();
            accessor.Setup(x => x.Context).Returns(_context);
            var guardrails = new Mock<IAIGuardrailResolutionService>();
            var rules = new[] { new AIGuardrailRule { EvaluatorId = "x", Name = "rule" } };
            guardrails.Setup(x => x.ResolveGuardrailsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIResolvedGuardrails
                {
                    PreGenerateRules = InputGuardrails ? rules : [],
                    PostGenerateRules = OutputGuardrails ? rules : [],
                });

            var tools = new List<AITool>
            {
                AIFunctionFactory.Create(() => "looked up", "lookup"),
                AIFunctionFactory.Create(() => { }, "nothing"),
                AIFunctionFactory.Create(() => new { Id = 7, Name = "Home" }, "record"),
                AIFunctionFactory.Create(string () => throw new ArgumentException("bad"), "boom"),
                AIFunctionFactory.Create(() => "remembered", "remember"),
                AIFunctionFactory.Create(
                    async (CancellationToken token) =>
                    {
                        request.Cancel();
                        await new TaskCompletionSource().Task.WaitAsync(token);
                        return "never";
                    },
                    "hang"),
                new ApprovalRequiredAIFunction(AIFunctionFactory.Create(
                    async (CancellationToken token) =>
                    {
                        Deleted++;
                        if (DeleteHangs)
                        {
                            request.Cancel();
                            await new TaskCompletionSource().Task.WaitAsync(token);
                        }

                        return "gone";
                    },
                    "delete")),
            };

            var client = new AIRunRecorderChatMiddleware(accessor.Object, guardrails.Object)
                .Apply(new FunctionInvokingChatClient(_model)
                {
                    FunctionInvoker = (context, token) =>
                    {
                        Invoked.Add(context.Function.Name);
                        return context.Function.InvokeAsync(context.Arguments, token);
                    },
                });
            var provider = Provider();
            var agent = new ChatClientAgent(client, new ChatClientAgentOptions
            {
                ChatOptions = new ChatOptions { Tools = tools },
                ChatHistoryProvider = provider,
            });
            _repository.Setup(r => r.UpdateSessionStateJsonAsync(ChatId, It.IsAny<Func<string?, Guid, string?>>(), It.IsAny<CancellationToken>()))
                .Callback((Guid _, Func<string?, Guid, string?> update, CancellationToken _) => _storedState = update(_storedState, Owner))
                .Returns(Task.CompletedTask);
            _repository.Setup(r => r.GetSessionStateJsonAsync(ChatId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => _storedState);
            var session = await provider.GetSessionStateAsync(ChatId) is { } restored
                ? await agent.DeserializeSessionAsync(restored)
                : await agent.CreateSessionAsync();

            var runLock = new Mock<IAIConversationRunLock>();
            runLock.Setup(l => l.HeartbeatAsync(ChatId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() =>
                {
                    Log.Add("heartbeat");
                    return HoldsLock;
                });
            runLock.Setup(l => l.ReleaseAsync(ChatId, It.IsAny<Guid>()))
                .Callback(() => Log.Add("release"))
                .Returns(Task.CompletedTask);
            var run = new AIConversationRun(
                ChatId, Guid.NewGuid(), _repository.Object, runLock.Object, TimeSpan.FromMinutes(1), NullLogger.Instance)
            {
                SaveTimeout = SaveTimeout ?? TimeSpan.FromSeconds(15),
            };

            provider.BindConversation(session, ChatId);
            provider.RecordRun(session, run);

            var events = Events(agent, session, messages, failAfterTheReply, _model.AtTheEnd, request.Token);
            var cutShort = ending is not null || failAfterTheReply || script.OfType<Blocked>().Any() || abandonAfter is not null;
            var read = 0;
            try
            {
                await foreach (var _ in ConversationRunStream.HoldAsync(run, events, request.Token))
                {
                    if (++read == abandonAfter)
                    {
                        break;
                    }
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or AIGuardrailBlockedException)
            {
                // How a cut short run ends.
                Error = ex is InvalidOperationException && ending is null ? ex : null;
            }

            // AIAgentService saves the session of a run that finished.
            if (!cutShort)
            {
                await provider.SaveSessionStateAsync(ChatId, await agent.SerializeSessionAsync(session));
            }
        }

        private string? _storedState;

        private static async IAsyncEnumerable<IAGUIEvent> Events(
            ChatClientAgent agent,
            AgentSession session,
            ChatMessage[] messages,
            bool failAfterTheReply,
            Action? cutShort,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var update in agent.RunStreamingAsync(messages, session, cancellationToken: cancellationToken))
            {
                yield return new RunStartedEvent { ThreadId = "t", RunId = "r" };

                // The model isn't called again after it asks for an approval, so the run is cut short here.
                if (cutShort is not null && update.Contents.OfType<ToolApprovalRequestContent>().Any())
                {
                    cutShort();
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            if (failAfterTheReply)
            {
                throw new InvalidOperationException("after the reply");
            }
        }
    }

    // Each call to the model plays the script up to its next tool call, as a model ends its turn there.
    private sealed class ScriptedModel : IChatClient
    {
        public Queue<Step> Script { get; set; } = new();

        public Action? AtTheEnd { get; set; }

        public List<ChatMessage> Saw { get; set; } = [];

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (Saw.Count == 0)
            {
                Saw = messages.ToList();
            }

            var messageId = Guid.NewGuid().ToString();
            while (Script.TryDequeue(out var step))
            {
                await Task.Yield();
                if (step is Blocked)
                {
                    throw new AIGuardrailBlockedException(new AIGuardrailEvaluationResult
                    {
                        Action = AIGuardrailAction.Block,
                        Phase = AIGuardrailPhase.PostGenerate,
                        RuleResults = [],
                    });
                }

                if (step is ParallelCalls parallel)
                {
                    yield return new ChatResponseUpdate(ChatRole.Assistant, [.. parallel.Items]) { MessageId = messageId };
                    yield break;
                }

                var content = ((Update)step).Content;
                yield return new ChatResponseUpdate(ChatRole.Assistant, [content]) { MessageId = messageId };
                if (content is FunctionCallContent)
                {
                    yield break;
                }
            }

            AtTheEnd?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
        }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
