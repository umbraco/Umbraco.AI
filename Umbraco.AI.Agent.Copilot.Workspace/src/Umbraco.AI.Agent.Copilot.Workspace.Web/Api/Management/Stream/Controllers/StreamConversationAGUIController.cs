using Asp.Versioning;

using Microsoft.Agents.AI;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Surfaces;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Agents;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Agents.Selection;
using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.Agent.Core.Surfaces;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Models;
using Umbraco.AI.AGUI.Streaming;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.Cms.Core.DependencyInjection;

using AIAgent = Umbraco.AI.Agent.Core.Agents.AIAgent;
using CoreConstants = Umbraco.AI.Core.Constants;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Api.Management.Stream.Controllers;

/// <summary>
/// Streams a persisted Copilot Workspace conversation with AG-UI (SSE), loading and persisting history
/// through the durable conversation store. This is the one endpoint that binds a run to a conversation;
/// access is enforced here at the bind point (owner or collaborator), one reply runs at a time, everything
/// runs as the sender, and persistence is attached via
/// <see cref="AIAgentExecutionOptions.ConversationHistory"/> so the whole run goes through the single
/// <see cref="IAIAgentService"/> assembly path (no duplicated orchestration).
/// </summary>
[ApiVersion("1.0")]
public class StreamConversationAGUIController : CopilotWorkspaceStreamControllerBase
{
    private readonly IAIProjectService _projectService;
    private readonly IAIAgentService _agentService;
    private readonly IAIAgentSelectionService _selectionService;
    private readonly IAGUIMessageConverter _messageConverter;
    private readonly IAGUIToolConverter _toolConverter;
    private readonly ConversationChatHistoryProvider _historyProvider;
    private readonly AIAgentScopeValidator _scopeValidator;
    private readonly AIAgentSurfaceCollection _surfaces;
    private readonly AIConversationRunCoordinator _runs;
    private readonly CopilotWorkspaceRunRelay _relay;

    /// <summary>Initializes a new instance of the <see cref="StreamConversationAGUIController"/> class.</summary>
    [Obsolete("Use the constructor that accepts an IAIAgentSelectionService and IAGUIMessageConverter so that 'auto' conversations run through the pluggable selector chain. Will be removed in v20.")]
    public StreamConversationAGUIController(
        IAIConversationService conversationService,
        IAIProjectService projectService,
        IAIAgentService agentService,
        IAGUIToolConverter toolConverter,
        ConversationChatHistoryProvider historyProvider)
        : this(
            conversationService,
            projectService,
            agentService,
            StaticServiceProvider.Instance.GetRequiredService<IAIAgentSelectionService>(),
            StaticServiceProvider.Instance.GetRequiredService<IAGUIMessageConverter>(),
            toolConverter,
            historyProvider,
            StaticServiceProvider.Instance.GetRequiredService<AIAgentScopeValidator>(),
            StaticServiceProvider.Instance.GetRequiredService<AIAgentSurfaceCollection>(),
            StaticServiceProvider.Instance.GetRequiredService<AIConversationRunCoordinator>(),
            StaticServiceProvider.Instance.GetRequiredService<CopilotWorkspaceRunRelay>())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="StreamConversationAGUIController"/> class.</summary>
    [Obsolete("Use the constructor that accepts an AIAgentScopeValidator and AIAgentSurfaceCollection so that a conversation's named agent is checked against the Copilot Workspace surface. Will be removed in v20.")]
    public StreamConversationAGUIController(
        IAIConversationService conversationService,
        IAIProjectService projectService,
        IAIAgentService agentService,
        IAIAgentSelectionService selectionService,
        IAGUIMessageConverter messageConverter,
        IAGUIToolConverter toolConverter,
        ConversationChatHistoryProvider historyProvider)
        : this(
            conversationService,
            projectService,
            agentService,
            selectionService,
            messageConverter,
            toolConverter,
            historyProvider,
            StaticServiceProvider.Instance.GetRequiredService<AIAgentScopeValidator>(),
            StaticServiceProvider.Instance.GetRequiredService<AIAgentSurfaceCollection>(),
            StaticServiceProvider.Instance.GetRequiredService<AIConversationRunCoordinator>(),
            StaticServiceProvider.Instance.GetRequiredService<CopilotWorkspaceRunRelay>())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="StreamConversationAGUIController"/> class.</summary>
    [Obsolete("Use the constructor that accepts an AIConversationRunCoordinator. Will be removed in v21.")]
    public StreamConversationAGUIController(
        IAIConversationService conversationService,
        IAIProjectService projectService,
        IAIAgentService agentService,
        IAIAgentSelectionService selectionService,
        IAGUIMessageConverter messageConverter,
        IAGUIToolConverter toolConverter,
        ConversationChatHistoryProvider historyProvider,
        AIAgentScopeValidator scopeValidator,
        AIAgentSurfaceCollection surfaces)
        : this(
            conversationService,
            projectService,
            agentService,
            selectionService,
            messageConverter,
            toolConverter,
            historyProvider,
            scopeValidator,
            surfaces,
            StaticServiceProvider.Instance.GetRequiredService<AIConversationRunCoordinator>(),
            StaticServiceProvider.Instance.GetRequiredService<CopilotWorkspaceRunRelay>())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="StreamConversationAGUIController"/> class.</summary>
    /// <remarks>
    /// Marked as the activation constructor: MVC builds controllers through
    /// <c>ActivatorUtilities</c>, which requires exactly one applicable constructor and throws when
    /// it can satisfy more than one. Keeping the obsolete overloads around for binary compatibility
    /// means this attribute is what stops activation becoming ambiguous.
    /// </remarks>
    [ActivatorUtilitiesConstructor]
    public StreamConversationAGUIController(
        IAIConversationService conversationService,
        IAIProjectService projectService,
        IAIAgentService agentService,
        IAIAgentSelectionService selectionService,
        IAGUIMessageConverter messageConverter,
        IAGUIToolConverter toolConverter,
        ConversationChatHistoryProvider historyProvider,
        AIAgentScopeValidator scopeValidator,
        AIAgentSurfaceCollection surfaces,
        AIConversationRunCoordinator runs,
        CopilotWorkspaceRunRelay relay)
    {
        _runs = runs;
        _relay = relay;
        _projectService = projectService;
        _agentService = agentService;
        _selectionService = selectionService;
        _messageConverter = messageConverter;
        _toolConverter = toolConverter;
        _historyProvider = historyProvider;
        _scopeValidator = scopeValidator;
        _surfaces = surfaces;
    }

    /// <summary>
    /// Runs the conversation's agent with an AG-UI streaming response (SSE), persisting the new turn.
    /// </summary>
    /// <param name="id">The conversation id (also the AG-UI threadId for file scoping).</param>
    /// <param name="request">The AG-UI run request (the new inbound messages, tools, and context).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>An AG-UI event stream, or a problem response if the conversation/agent is unavailable.</returns>
    [HttpPost("{id:guid}/stream-agui")]
    [MapToApiVersion("1.0")]
    [Produces("text/event-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IResult> StreamAgentAGUI(
        Guid id,
        AGUIRunRequest request,
        CancellationToken cancellationToken = default)
    {
        // Access pinned at the ConversationId bind point (B7): a conversation the caller neither owns nor
        // collaborates on is indistinguishable from missing, so a Viewer gets 404 too.
        var conversation = await _runs.FindConversationAsync(id, cancellationToken);
        if (conversation is null)
        {
            return ConversationNotFound();
        }

        var start = await _runs.TryStartAsync(id, cancellationToken);
        if (start.Run is not { } run)
        {
            if (start.ConversationGone)
            {
                return ConversationNotFound();
            }

            _relay.RunRefused(id, start.SenderUserKey, SentMessageIds(request));
            return ReplyAlreadyRunning(start);
        }

        // Every way out but a stream that takes the lock over must free it.
        var streaming = false;
        try
        {
            // Held until the lock is free, when the next queued message gets its turn.
            var queued = _relay.BeginRun(id, run.UserKey, SentMessageIds(request));
            run.OnReleased(queued.End);

            // Setup can be slow (agent selection may ask a model), so the lock is kept from here.
            await using var heartbeat = run.KeepAlive();

            var (events, refusal) = await PrepareRunAsync(conversation, run, request, cancellationToken);
            if (refusal is not null)
            {
                return refusal;
            }

            // In case the result is never read: nothing then ends the stream that would release.
            HttpContext?.Response.OnCompleted(run.ReleaseAsync);
            streaming = true;
            // Outside the lock's wrapper, so other members hear the run has finished once it is saved and free.
            return new AGUIEventStreamResult(_relay.RelayAsync(
                queued,
                ConversationRunStream.HoldAsync(run, events!, cancellationToken, queued.Closing),
                sentMessages: () => CopilotWorkspaceSentMessages.Of(run.Recorder)));
        }
        finally
        {
            if (!streaming)
            {
                await run.ReleaseAsync();
            }
        }
    }

    private async Task<(IAsyncEnumerable<IAGUIEvent>? Events, IResult? Refusal)> PrepareRunAsync(
        AIConversation conversation,
        AIConversationRun run,
        AGUIRunRequest request,
        CancellationToken cancellationToken)
    {
        var id = conversation.Id;

        // The conversation id is the AG-UI threadId (threadId := conversationId): uploaded files are
        // stored under the run's threadId, while history rehydration, conversation delete and the file
        // lifecycle provider all look them up by conversation id. The client sends its own random
        // threadId, so pin it to the route id rather than trusting the client value (#748).
        request.ThreadId = id.ToString();

        // Only the sender's own open approvals can be answered. Another person's isn't theirs, and a closed one
        // would repeat a tool call, or run an action a second time.
        var approvalCallIds = ApprovalCallIds(request);
        if (await _historyProvider.FindApprovalRefusalAsync(id, approvalCallIds, cancellationToken) is { } refusal)
        {
            return (null, Results.Problem(new ProblemDetails
            {
                Type = "Error",
                Title = "Approval not available",
                Detail = refusal,
                Status = StatusCodes.Status403Forbidden,
            }));
        }

        // The client's own history is not taken on trust. This comes before anything reads the messages, so
        // what is left out can't steer the agent pick either.
        var (hasSomethingToAnswer, turnToContinue) = await _historyProvider.AcceptFromRequestAsync(
            id, conversation.UserKey, conversation.Access == AIConversationAccessLevel.Owner, request, cancellationToken);

        // A run with nothing to reply to would add a reply nobody asked for, and deny pending approvals on the way.
        // Not 409: the client sends the same request again on that.
        if (!hasSomethingToAnswer)
        {
            return (null, Results.Problem(new ProblemDetails
            {
                Type = "Error",
                Title = "Nothing to reply to",
                Detail = "The request holds no new message or tool result from you, and nothing is waiting for your reply.",
                Status = StatusCodes.Status400BadRequest,
            }));
        }

        // The sender moves on from their own waiting approvals when they send a new message. Answering only some
        // of a reply's calls moves on from the rest of that reply. Nothing else cancels one.
        var sentMessage = request.Messages?.Any(m => m.Role == AGUIMessageRole.User) == true;

        // Tool metadata travels inline via AGUITool.Metadata per AG-UI spec — computed once and reused
        // both for the (possible) auto-selection input and the eventual run.
        var frontendTools = _toolConverter.ConvertToFrontendTools(request.Tools);

        // Resolve the agent (explicit choice stored on the conversation, else auto-select for the
        // Workspace surface). Defined fallback (S10): fail cleanly here rather than mid-stream.
        // A named agent the user may no longer use is refused (403) here, before the SSE response starts:
        // the run only throws once its stream is enumerated, which is too late for a status code. Reading
        // the conversation never gets this far, so an old chat stays readable.
        AIAgent? explicitAgent;
        try
        {
            explicitAgent = await TryGetExplicitAvailableAgentAsync(conversation.AgentIdOrAlias, cancellationToken);
        }
        catch (AIAgentNotAvailableException)
        {
            return (null, Results.Problem(new ProblemDetails
            {
                Type = "Error",
                Title = AIAgentNotAvailableProblem.Title,
                Detail = AIAgentNotAvailableProblem.Detail,
                Status = StatusCodes.Status403Forbidden,
            }));
        }

        Guid agentId;
        AIAgentSelectionResult? selection = null;
        if (explicitAgent is not null)
        {
            agentId = explicitAgent.Id;
        }
        else
        {
            selection = await SelectAgentAsync(run, request, frontendTools, cancellationToken);
            if (selection is null)
            {
                return (null, Results.NotFound(new ProblemDetails
                {
                    Type = "Error",
                    Title = "No agent available",
                    Detail = "No active agent is available for the Copilot Workspace surface.",
                    Status = StatusCodes.Status404NotFound,
                }));
            }

            agentId = selection.Agent.Id;
        }

        // Attach persistence to this run (option A): the concrete session binding travels as a delegate
        // so the Agent layer stays ignorant of the conversation store.
        var binding = new AIConversationHistoryBinding(
            _historyProvider,
            id,
            session =>
            {
                _historyProvider.BindConversation(session, id);
                _historyProvider.RecordRun(session, run);
                if (turnToContinue is not null)
                {
                    _historyProvider.ContinueTurn(session, turnToContinue);
                }
            })
        {
            // On an approval resume after a reload, the original tool call lives only in persisted
            // history — recover it so the run can correlate the approval rather than skip it (B2).
            ResolveApprovalToolCalls = async (callIds, ct) =>
                await _historyProvider.GetApprovalToolCallsAsync(id, callIds, ct),

            // The sender's own requests this run leaves unanswered are denied ahead of what they sent, so the
            // model sees them settled. Everyone else's stay open.
            ResolveDanglingApprovalRequests = async ct => sentMessage
                ? await _historyProvider.GetDanglingApprovalRequestsAsync(id, ct)
                : await _historyProvider.GetUnansweredInSameReplyAsync(id, approvalCallIds, ct),

            // A fresh AgentSession is created per HTTP request (below), but session-scoped decorators
            // (e.g. tool-approval-response binding) record their own state directly on the session
            // object rather than in chat history. Restore/persist it explicitly so that state survives
            // across requests the same way the chat messages do.
            LoadSessionState = async ct => await _historyProvider.GetSessionStateAsync(id, ct),
            SaveSessionState = async (state, ct) => await _historyProvider.SaveSessionStateAsync(id, state, ct),

            // A dropped connection can leave the browser's own "already sent" bookkeeping stale, so a
            // plain follow-up turn can resend a leading run of messages this conversation already holds,
            // or the browser can carry on not knowing what actually got saved. PersistenceSync guards
            // both ends of that gap (umbraco/Umbraco.AI#375).
            PersistenceSync = new AIConversationPersistenceSync(
                DropAlreadyPersistedLeadingMessages: async (messages, ct) =>
                    await _historyProvider.DropAlreadyPersistedLeadingMessagesAsync(id, messages, ct),
                ResolveLastPersistedMessageId: async ct =>
                    await _historyProvider.GetLastPersistedMessageIdAsync(id, ct))
            {
                NameSnapshotMessages = (messages, ct) => _historyProvider.NameSnapshotSendersAsync(id, messages, ct),
            },
        };

        var options = new AIAgentExecutionOptions
        {
            ConversationHistory = binding,
            AdditionalProperties = await BuildRuntimeContextAsync(conversation, cancellationToken),
            // Only the auto path has a Selection to record - the explicit path (SPEC "Copilot
            // Workspace" 1) keeps running with no selection, like it did before this method existed.
            Selection = selection,
        };

        var events = _agentService.StreamAgentAGUIAsync(agentId, request, frontendTools, options, cancellationToken);

        // Prepend agent_selected when auto mode picked the agent, same as the plain Copilot endpoint.
        if (selection is not null)
        {
            events = AGUIAgentSelectedEvent.Prepend(events, selection, cancellationToken);
        }

        return (events, null);
    }

    private static IResult ConversationNotFound() => Results.NotFound(new ProblemDetails
    {
        Type = "Error",
        Title = "Conversation not found",
        Detail = "The specified conversation could not be found for the current user.",
        Status = StatusCodes.Status404NotFound,
    });

    private static IResult ReplyAlreadyRunning(AIConversationRunStart start)
    {
        var problem = new ProblemDetails
        {
            Type = "Error",
            Title = "A reply is already running",
            Detail = "Send your message again when it has finished.",
            Status = StatusCodes.Status409Conflict,
        };
        problem.Extensions["activeRunUserKey"] = start.HolderUserKey;
        problem.Extensions["activeRunUserName"] = start.HolderUserName;
        return Results.Problem(problem);
    }

    // The ids of the user messages sent with this request: a queued one among them has had its turn.
    private static List<Guid> SentMessageIds(AGUIRunRequest request)
        => (request.Messages ?? [])
            .Where(m => m.Role == AGUIMessageRole.User)
            .Select(m => Guid.TryParse(m.Id, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToList();

    // The tool calls this request's resume entries approve or deny.
    private static List<string> ApprovalCallIds(AGUIRunRequest request)
        => (request.Resume ?? [])
            .Select(e => AGUIInterruptKind.GetCallId(e.InterruptId))
            .OfType<string>()
            .ToList();

    /// <summary>
    /// Resolves the conversation's explicitly stored agent (by id or alias), when it names one that can
    /// still run in Workspace: usable by the current user, active, opted in to the <c>copilot-workspace</c> surface, and allowed by its
    /// scope rules. Returns null for an unset/"auto" conversation, or a named agent that is missing or
    /// unavailable - every such case falls back to auto-selection (SPEC "Copilot Workspace" 1-2).
    /// </summary>
    private async Task<AIAgent?> TryGetExplicitAvailableAgentAsync(string? idOrAlias, CancellationToken cancellationToken)
    {
        if (CopilotWorkspaceAgentAvailability.IsAuto(idOrAlias))
        {
            return null;
        }

        var agent = await CopilotWorkspaceAgentAvailability.FindAgentForUseAsync(_agentService, idOrAlias!, cancellationToken);

        return agent is not null && CopilotWorkspaceAgentAvailability.IsAvailable(agent, _scopeValidator, _surfaces)
            ? agent
            : null;
    }

    /// <summary>
    /// Runs the pluggable selector chain (SPEC "Copilot Workspace" 2-3) for an auto conversation: this
    /// turn's converted messages (falling back to the last persisted user message text on a regenerate,
    /// which carries no inbound user message of its own), the frontend tools, and the previous pick -
    /// the agent that produced the conversation's newest assistant message, if any.
    /// </summary>
    private async Task<AIAgentSelectionResult?> SelectAgentAsync(
        AIConversationRun run,
        AGUIRunRequest request,
        IEnumerable<AIFrontendTool>? frontendTools,
        CancellationToken cancellationToken)
    {
        var messages = _messageConverter.ConvertToChatMessages(request.Messages);
        if (!messages.Any(m => m.Role == ChatRole.User && !string.IsNullOrWhiteSpace(m.Text)))
        {
            var lastUserMessage = await run.GetLastUserMessageTextAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(lastUserMessage))
            {
                messages = [.. messages, new ChatMessage(ChatRole.User, lastUserMessage)];
            }
        }

        var input = new AIAgentSelectionInput
        {
            SurfaceId = CopilotWorkspaceAgentSurface.SurfaceId,
            AvailabilityContext = new AgentAvailabilityContext { Surface = CopilotWorkspaceAgentSurface.SurfaceId },
            Messages = messages,
            // Deliberately empty: Workspace sends no AG-UI request context items - grounding (project/
            // conversation instructions, resources, referenced AIContext ids) reaches the run via
            // AIAgentExecutionOptions.AdditionalProperties (see BuildRuntimeContextAsync), not here.
            ContextItems = [],
            FrontendTools = frontendTools?.ToList() ?? [],
            PreviousAgentId = await run.GetLastAssistantAgentIdAsync(cancellationToken),
        };

        return await _selectionService.SelectAgentAsync(input, cancellationToken);
    }


    /// <summary>
    /// Builds the runtime-context properties injected into the run by stacking two layers: the owning
    /// project's grounding (framing, instructions, resources, referenced <c>AIContext</c> ids — see
    /// <see cref="ProjectRuntimeContextBuilder"/>) and the conversation's <em>own</em> attached
    /// contexts/resources (<see cref="ConversationRuntimeContextBuilder"/>). Returns null when neither
    /// layer contributes anything, leaving resolution untouched.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, object?>?> BuildRuntimeContextAsync(
        AIConversation conversation,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, object?>? projectContext = null;
        if (conversation.ProjectId is { } projectId)
        {
            // The sender's access to the project decides, not their access to the chat: a share on the chat
            // alone gives none, and returns null here.
            var project = await _projectService.GetProjectForReaderAsync(projectId, cancellationToken);
            projectContext = project is null
                ? ProjectRuntimeContextBuilder.BuildWithoutAccess(projectId)
                : ProjectRuntimeContextBuilder.Build(project);
        }

        var conversationContext = ConversationRuntimeContextBuilder.Build(conversation);

        return MergeRuntimeContext(projectContext, conversationContext);
    }

    /// <summary>
    /// Merges the project and conversation runtime-context property bags: referenced context ids are
    /// concatenated and de-duplicated (project order first), and resources are appended project-first
    /// so the project's framing/instructions still lead the injected block.
    /// </summary>
    private static IReadOnlyDictionary<string, object?>? MergeRuntimeContext(
        IReadOnlyDictionary<string, object?>? projectContext,
        IReadOnlyDictionary<string, object?>? conversationContext)
    {
        if (projectContext is null)
        {
            return conversationContext;
        }

        if (conversationContext is null)
        {
            return projectContext;
        }

        var merged = new Dictionary<string, object?>(projectContext);

        var ids = new List<Guid>();
        CollectContextIds(projectContext, ids);
        CollectContextIds(conversationContext, ids);
        if (ids.Count > 0)
        {
            merged[CoreConstants.ContextKeys.AdditionalContextIds] = ids.Distinct().ToList();
        }

        var resources = new List<AIContextResolverResource>();
        CollectResources(projectContext, resources);
        CollectResources(conversationContext, resources);
        if (resources.Count > 0)
        {
            merged[CoreConstants.ContextKeys.AdditionalResources] = resources;
        }

        return merged;
    }

    private static void CollectContextIds(IReadOnlyDictionary<string, object?> context, List<Guid> into)
    {
        if (context.TryGetValue(CoreConstants.ContextKeys.AdditionalContextIds, out var value)
            && value is IEnumerable<Guid> ids)
        {
            into.AddRange(ids);
        }
    }

    private static void CollectResources(IReadOnlyDictionary<string, object?> context, List<AIContextResolverResource> into)
    {
        if (context.TryGetValue(CoreConstants.ContextKeys.AdditionalResources, out var value)
            && value is IEnumerable<AIContextResolverResource> resources)
        {
            into.AddRange(resources);
        }
    }
}
