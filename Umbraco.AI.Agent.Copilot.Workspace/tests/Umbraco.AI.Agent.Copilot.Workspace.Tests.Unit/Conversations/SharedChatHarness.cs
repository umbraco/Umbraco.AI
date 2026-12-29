using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.Agents.AI;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Surfaces;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Api.Management.Stream.Controllers;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Agents.Selection;
using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Core.Surfaces;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Models;
using Umbraco.AI.AGUI.Streaming;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.Guardrails.Evaluators;
using Umbraco.AI.Core.Guardrails.Resolvers;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Tools;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using AIAgent = Umbraco.AI.Agent.Core.Agents.AIAgent;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// One shared chat between Anna (its owner) and Ben (a collaborator), driven through the real stream
/// controller. The controller, history provider, AG-UI streaming service, MAF agent, tool loop and run
/// recorder are real; the model, the stores and the agent service around them are fakes.
/// </summary>
internal sealed class SharedChatHarness
{
    public static readonly Guid Anna = Guid.NewGuid();
    public static readonly Guid Ben = Guid.NewGuid();

    private static readonly AIAgent ExplicitAgent = new()
    {
        Id = Guid.NewGuid(),
        Alias = "writer",
        Name = "Writer",
        IsActive = true,
        SurfaceIds = [CopilotWorkspaceAgentSurface.SurfaceId],
    };

    private readonly Guid _conversationId = Guid.NewGuid();
    private readonly List<AIMessage> _rows = [];
    private readonly Mock<IAIConversationRepository> _repository = new();
    private readonly Queue<Reply> _script = new();
    private readonly AIRuntimeContext _context = new([]);
    private readonly RelayFixture _relay = new();
    private string? _sessionState;
    private Guid _signedIn = Anna;

    public SharedChatHarness()
    {
        _repository.Setup(r => r.GetByIdAsync(_conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AIConversation
            {
                Id = _conversationId,
                UserKey = Anna,
                AgentIdOrAlias = ExplicitAgent.Id.ToString(),
            });
        _repository.Setup(r => r.GetAccessFactsAsync(_conversationId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversationAccessFacts(false, false, false, true));
        _repository.Setup(r => r.GetMessagesAsync(_conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _rows.ToList());
        _repository.Setup(r => r.AddMessagesAsync(_conversationId, It.IsAny<IReadOnlyList<AIMessage>>(), It.IsAny<CancellationToken>()))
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
        _repository.Setup(r => r.CloseApprovalRequestsAsync(
                _conversationId, It.IsAny<IReadOnlyDictionary<string, AIToolApprovalClosure>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, IReadOnlyDictionary<string, AIToolApprovalClosure> closures, CancellationToken _) =>
            {
                BeforeClose?.Invoke();
                return Close(closures);
            });
        _repository.Setup(r => r.GetSessionStateJsonAsync(_conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _sessionState);
        _repository.Setup(r => r.UpdateSessionStateJsonAsync(_conversationId, It.IsAny<Func<string?, Guid, string?>>(), It.IsAny<CancellationToken>()))
            .Callback((Guid _, Func<string?, Guid, string?> update, CancellationToken _) => _sessionState = update(_sessionState, Anna))
            .Returns(Task.CompletedTask);
    }

    /// <summary>What happens elsewhere after the run's approval is checked and before its history is read.</summary>
    public Action? BeforeRun { get; set; }

    /// <summary>What happens elsewhere just before the run marks what it is about to do.</summary>
    public Action? BeforeClose { get; set; }

    /// <summary>The tools the streaming service knows, for what it shows when it asks for approval.</summary>
    public List<IAITool> Tools { get; } = [];

    /// <summary>How often the tool really ran.</summary>
    public int Runs { get; private set; }

    /// <summary>Whether the run's heartbeat is still answered with "you hold the lock".</summary>
    public bool HoldsLock { get; set; } = true;

    /// <summary>The history the model was given the last time it was called.</summary>
    public List<ChatMessage> ModelSaw { get; private set; } = [];

    /// <summary>Every history the model was given that a strict provider would refuse.</summary>
    public List<string> InvalidHistories { get; } = [];

    /// <summary>Everything sent to clients, as one text.</summary>
    public string Wire { get; private set; } = string.Empty;

    public RelayFixture Relay => _relay;

    public IReadOnlyList<AIMessage> Rows => _rows;

    public IAIConversationRepository Repository => _repository.Object;

    public Guid ConversationId => _conversationId;

    public IEnumerable<ChatMessage> Stored => _rows.Select(r => AIStoredMessageMapper.TryDeserialize(r.ContentJson)!);

    public string StoredJson => string.Join("\n", _rows.Select(r => r.ContentJson));

    /// <summary>The ids of the calls with a request that has no stored answer.</summary>
    public List<string> Unanswered
    {
        get
        {
            var contents = Stored.SelectMany(m => m.Contents).ToList();
            var answered = contents.OfType<ToolApprovalResponseContent>().Select(r => r.RequestId).ToHashSet();
            return contents.OfType<ToolApprovalRequestContent>()
                .Where(r => !answered.Contains(r.RequestId))
                .Select(r => r.ToolCall.CallId)
                .ToList();
        }
    }

    public string ModelSawText => Describe(ModelSaw);

    public static string Describe(IEnumerable<ChatMessage> messages)
        => string.Join(" / ", messages.Where(m => m.Role != ChatRole.System).Select(m => m.Role.Value + ":" + string.Join("+", m.Contents.Select(c => c switch
        {
            TextContent t => t.Text,
            FunctionCallContent f => $"call {f.CallId}",
            FunctionResultContent f => $"result {f.CallId}={f.Result}",
            TextReasoningContent => "thought",
            ToolApprovalRequestContent q => $"asks {q.ToolCall.CallId}",
            ToolApprovalResponseContent a => $"{(a.Approved ? "approves" : "denies")} {a.ToolCall.CallId}: {a.Reason}",
            _ => c.GetType().Name,
        }))));

    // --- What the model does next ---

    public static AIContent Call(string callId, int amount = 5)
        => new FunctionCallContent(callId, "add_to_counter", new Dictionary<string, object?> { ["counter"] = "home", ["amount"] = amount });

    public static AIContent NoArgumentCall(string callId) => new FunctionCallContent(callId, "add_visit");

    public static AIContent Thought() => new TextReasoningContent("hmm") { ProtectedData = "signed" };

    /// <summary>The model's next replies, one per call to it. When none are left it says "ok".</summary>
    public SharedChatHarness Replies(params AIContent[] contents)
    {
        _script.Enqueue(new Reply(contents, null));
        return this;
    }

    /// <summary>The model's next call fails.</summary>
    public SharedChatHarness Fails()
    {
        _script.Enqueue(new Reply([], () => new InvalidOperationException("model down")));
        return this;
    }

    /// <summary>A guardrail blocks the model's next reply.</summary>
    public SharedChatHarness IsBlocked()
    {
        _script.Enqueue(new Reply([], () => new AIGuardrailBlockedException(new AIGuardrailEvaluationResult
        {
            Action = AIGuardrailAction.Block,
            Phase = AIGuardrailPhase.PostGenerate,
            RuleResults = [],
        })));
        return this;
    }

    // --- What people do ---

    /// <summary>Sends a message.</summary>
    public Task<Outcome> SayAsync(Guid user, string text)
        => RunAsync(user, [new AGUIMessage { Id = Guid.NewGuid().ToString(), Role = AGUIMessageRole.User, Content = text }], []);

    /// <summary>Clicks approve or deny.</summary>
    public Task<Outcome> AnswerAsync(Guid user, string callId, bool approve)
        => AnswerAsync(user, (callId, approve));

    public Task<Outcome> AnswerAsync(Guid user, params (string CallId, bool Approve)[] answers)
        => RunAsync(user, [], answers);

    /// <summary>Redoes the last user turn.</summary>
    public async Task<Outcome> RedoAsync(Guid user)
    {
        var last = _rows.FindLastIndex(r => AIStoredMessageMapper.IsFromUser(AIStoredMessageMapper.TryDeserialize(r.ContentJson)!));
        _rows.RemoveRange(last + 1, _rows.Count - last - 1);
        return await RunAsync(user, [], []);
    }

    private async Task<Outcome> RunAsync(Guid user, AGUIMessage[] messages, (string CallId, bool Approve)[] answers)
    {
        _signedIn = user;
        _context.SetValue(AIRunRecorder.ContextKey, null);
        var request = new AGUIRunRequest
        {
            ThreadId = _conversationId.ToString(),
            RunId = Guid.NewGuid().ToString(),
            Messages = messages,
            Resume = answers.Length == 0
                ? null
                : answers.Select(a => new AGUIResumeEntry
                {
                    InterruptId = $"approval:{a.CallId}",
                    Status = AGUIResumeStatus.Resolved,
                    Payload = JsonSerializer.SerializeToElement(new { approved = a.Approve }),
                }).ToList(),
        };

        var result = await Controller().StreamAgentAGUI(_conversationId, request, default);
        if (result is not AGUIEventStreamResult)
        {
            var problem = (ProblemDetails)((IValueHttpResult)result).Value!;
            return new Outcome(problem.Status!.Value, problem.Detail);
        }

        var body = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Response.Body = body;
        await result.ExecuteAsync(context);
        var sent = System.Text.Encoding.UTF8.GetString(body.ToArray());
        Wire += sent;

        return new Outcome(200, sent.Contains("\"RUN_ERROR\"") ? sent : null);
    }

    /// <summary>Closes requests as the store does, returning the ids that were still open.</summary>
    public IReadOnlyCollection<string> Close(IReadOnlyDictionary<string, AIToolApprovalClosure> closures)
    {
        var closed = new HashSet<string>();
        for (var i = 0; i < _rows.Count; i++)
        {
            var message = AIStoredMessageMapper.TryDeserialize(_rows[i].ContentJson)!;
            var changed = false;
            foreach (var request in message.Contents.OfType<ToolApprovalRequestContent>())
            {
                if (closures.TryGetValue(request.RequestId, out var closure)
                    && AIToolApprovals.Close(request, closure))
                {
                    changed = true;
                    closed.Add(request.RequestId);
                }
            }

            if (changed)
            {
                _rows[i] = AIStoredMessageMapper.WithMessage(_rows[i], message);
            }
        }

        return closed;
    }

    private StreamConversationAGUIController Controller()
    {
        var user = new Mock<IUser>();
        var key = _signedIn;
        user.Setup(x => x.Key).Returns(key);
        var security = new Mock<IBackOfficeSecurityAccessor>();
        security.Setup(x => x.BackOfficeSecurity!.CurrentUser).Returns(user.Object);
        var users = new Mock<IUserService>();
        users.Setup(x => x.GetAsync(It.IsAny<IEnumerable<Guid>>())).ReturnsAsync([]);

        var accessor = new Mock<IAIRuntimeContextAccessor>();
        accessor.Setup(x => x.Context).Returns(_context);

        var history = new ConversationChatHistoryProvider(
            _repository.Object,
            Mock.Of<IAIFileStore>(),
            accessor.Object,
            NullLogger<ConversationChatHistoryProvider>.Instance,
            ResentTurnFixtures.Repairer(_repository.Object),
            security.Object,
            users.Object,
            TestRedactor.Create());

        var runLock = new Mock<IAIConversationRunLock>();
        runLock.Setup(l => l.TryTakeAsync(_conversationId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversationRunLockResult(Guid.NewGuid(), null));
        runLock.Setup(l => l.HeartbeatAsync(_conversationId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => HoldsLock);
        runLock.Setup(l => l.ReleaseAsync(_conversationId, It.IsAny<Guid>())).Returns(Task.CompletedTask);

        var runs = new AIConversationRunCoordinator(
            _repository.Object, runLock.Object, security.Object, users.Object, NullLogger<AIConversationRunCoordinator>.Instance);

        var agents = new Mock<IAIAgentService>();
        agents.Setup(x => x.GetAgentAsync(ExplicitAgent.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ExplicitAgent);
        agents.Setup(x => x.GetAgentForUseAsync(ExplicitAgent.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ExplicitAgent);
        agents
            .Setup(x => x.StreamAgentAGUIAsync(
                It.IsAny<Guid>(), It.IsAny<AGUIRunRequest>(), It.IsAny<IEnumerable<AIFrontendTool>?>(),
                It.IsAny<AIAgentExecutionOptions>(), It.IsAny<CancellationToken>()))
            .Returns((Guid _, AGUIRunRequest run, IEnumerable<AIFrontendTool>? _, AIAgentExecutionOptions options, CancellationToken token)
                => RunAgentAsync(run, options.ConversationHistory!, accessor.Object, token));

        var frontendTools = new Mock<IAGUIToolConverter>();
        frontendTools.Setup(x => x.ConvertToFrontendTools(It.IsAny<IEnumerable<AGUITool>?>())).Returns([]);

        return new StreamConversationAGUIController(
            Mock.Of<IAIConversationService>(),
            Mock.Of<IAIProjectService>(),
            agents.Object,
            Mock.Of<IAIAgentSelectionService>(),
            new AGUIMessageConverter(),
            frontendTools.Object,
            history,
            new AIAgentScopeValidator(),
            new AIAgentSurfaceCollection(() => [new CopilotWorkspaceAgentSurface()]),
            runs,
            _relay.Relay);
    }

    // The order AIAgentService does it in.
    private async IAsyncEnumerable<IAGUIEvent> RunAgentAsync(
        AGUIRunRequest request,
        AIConversationHistoryBinding binding,
        IAIRuntimeContextAccessor accessor,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var guardrails = new Mock<IAIGuardrailResolutionService>();
        guardrails.Setup(x => x.ResolveGuardrailsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIResolvedGuardrails { PreGenerateRules = [], PostGenerateRules = [] });

        var client = new AIRunRecorderChatMiddleware(accessor, guardrails.Object)
            .Apply(new FunctionInvokingChatClient(new Model(this)));
        var agent = new ChatClientAgent(client, new ChatClientAgentOptions
        {
            ChatOptions = new ChatOptions
            {
                AllowMultipleToolCalls = false,
                Tools =
                [
                    new ApprovalRequiredAIFunction(AIFunctionFactory.Create(
                        (string counter, int amount) =>
                        {
                            Runs++;
                            return $"Added {amount} to {counter}.";
                        },
                        "add_to_counter")),
                    new ApprovalRequiredAIFunction(AIFunctionFactory.Create(
                        () =>
                        {
                            Runs++;
                            return "Visit added.";
                        },
                        "add_visit")),
                ],
            },
            ChatHistoryProvider = binding.Provider,
        });

        var persisted = await binding.LoadSessionState!(cancellationToken);
        var session = persisted is { } state
            ? await agent.DeserializeSessionAsync(state, cancellationToken: cancellationToken)
            : await agent.CreateSessionAsync(cancellationToken);
        binding.BindSession(session);

        var resumed = (request.Resume ?? [])
            .Select(e => AGUIInterruptKind.GetCallId(e.InterruptId)!)
            .ToHashSet(StringComparer.Ordinal);
        var pending = await binding.ResolveApprovalToolCalls!(resumed, cancellationToken);
        var stale = (await binding.ResolveDanglingApprovalRequests!(cancellationToken))
            .Where(r => !resumed.Contains(r.ToolCall.CallId))
            .ToList();

        BeforeRun?.Invoke();

        var files = new Mock<IAGUIFileProcessor>();
        files.Setup(x => x.ProcessInboundAsync(It.IsAny<IEnumerable<AGUIMessage>?>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<AGUIMessage>? m, string _, CancellationToken _) =>
                new AGUIFileProcessorResult { RewrittenMessages = m ?? [], ResolvedMessages = m ?? [] });
        var streaming = new AGUIStreamingService(
            new AGUIMessageConverter(), files.Object, new AIToolCollection(() => Tools), NullLogger<AGUIStreamingService>.Instance);

        var failed = false;
        await foreach (var evt in streaming.StreamAgentAsync(
                           agent, request, null, session, pending, stale, binding.PersistenceSync, cancellationToken))
        {
            failed |= evt is Umbraco.AI.AGUI.Events.Lifecycle.RunErrorEvent;
            yield return evt;
        }

        if (!failed)
        {
            await binding.SaveSessionState!(
                await agent.SerializeSessionAsync(session, cancellationToken: cancellationToken), cancellationToken);
        }
    }

    public sealed record Outcome(int Status, string? Error)
    {
        /// <summary>The run happened and ended without an error.</summary>
        public bool Ok => Status == 200 && Error is null;
    }

    private sealed record Reply(AIContent[] Contents, Func<Exception>? Throws);

    // Plays the script, refusing a history a strict provider would refuse.
    private sealed class Model(SharedChatHarness chat) : IChatClient
    {
        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            chat.ModelSaw = messages.ToList();
            if (Problem(chat.ModelSaw) is { } problem)
            {
                chat.InvalidHistories.Add(problem + " in " + Describe(chat.ModelSaw));
                throw new InvalidOperationException(problem);
            }

            var reply = chat._script.TryDequeue(out var next) ? next : new Reply([new TextContent("ok")], null);
            if (reply.Throws is { } error)
            {
                throw error();
            }

            yield return new ChatResponseUpdate(ChatRole.Assistant, reply.Contents) { MessageId = Guid.NewGuid().ToString("N") };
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

        private static string? Problem(List<ChatMessage> messages)
        {
            if (messages.SelectMany(m => m.Contents).Any(c => c is ToolApprovalRequestContent or ToolApprovalResponseContent))
            {
                return "approval content reached the model";
            }

            var turns = new List<(bool Assistant, List<AIContent> Contents)>();
            foreach (var message in messages.Where(m => m.Role != ChatRole.System))
            {
                var assistant = message.Role == ChatRole.Assistant;
                if (turns.Count > 0 && turns[^1].Assistant == assistant)
                {
                    turns[^1].Contents.AddRange(message.Contents);
                }
                else
                {
                    turns.Add((assistant, [.. message.Contents]));
                }
            }

            var ids = new HashSet<string>();
            for (var i = 0; i < turns.Count; i++)
            {
                var calls = turns[i].Contents.OfType<FunctionCallContent>().Select(c => c.CallId).ToList();
                if (calls.Any(id => !ids.Add(id)))
                {
                    return "a call is there twice";
                }

                var results = i + 1 < turns.Count
                    ? turns[i + 1].Contents.OfType<FunctionResultContent>().Select(c => c.CallId).ToList()
                    : [];
                if (calls.Except(results).Any() || results.Except(calls).Any() || results.Count != results.Distinct().Count())
                {
                    return "calls and results don't match";
                }

                if (turns[i].Assistant && turns[i].Contents[^1] is TextReasoningContent)
                {
                    return "a reply ends on a thought";
                }
            }

            return null;
        }
    }
}
