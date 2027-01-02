using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.AGUI.Models;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Tools;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using AgentConstants = Umbraco.AI.Agent.Core.Constants;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// A MAF <see cref="ChatHistoryProvider"/> that persists conversation history in our EF-backed store
/// (via <see cref="IAIConversationRepository"/>) instead of the LLM service. This is the "third-party /
/// custom storage" pattern: <see cref="ProvideChatHistoryAsync"/> loads prior messages before each run
/// and <see cref="StoreChatHistoryAsync"/> persists the new request + response messages after it.
/// </summary>
/// <remarks>
/// <para>
/// A single instance is shared across all sessions, so it holds NO session-specific state in fields:
/// the bound conversation id lives in the <see cref="AgentSession"/> via <see cref="ProviderSessionState{TState}"/>,
/// and the repository is a DI singleton that opens its own scoped unit-of-work per call.
/// </para>
/// <para>
/// A message's <see cref="DataContent"/> parts (an uploaded image, say) are never written into
/// <see cref="AIMessage.ContentJson"/> as-is. <see cref="IAIFileStore"/> is the one place file bytes
/// live; storing them a second time here would leave two independently-aging copies of the same file.
/// Instead, on the way in (<see cref="StoreChatHistoryAsync"/>) each <see cref="DataContent"/> is swapped
/// for a small <see cref="UriContent"/> reference carrying the id it's stored under, and on the way out
/// (<see cref="ProvideChatHistoryAsync"/>) that reference is resolved back into real bytes before the
/// model sees it. See <see cref="AIFileContentMarker"/>.
/// </para>
/// </remarks>
public sealed class ConversationChatHistoryProvider : ChatHistoryProvider
{
    private const string AttachmentNamePropertyKey = "filename";

    /// <summary>Placeholder shown in place of an attachment the file store no longer has.</summary>
    internal const string MissingAttachmentPlaceholder = "[Attachment no longer available]";

    private readonly IAIConversationRepository _repository;
    private readonly IAIFileStore _fileStore;
    private readonly IAIRuntimeContextAccessor _runtimeContextAccessor;
    private readonly ILogger<ConversationChatHistoryProvider> _logger;
    private readonly AIRepeatedTurnRepairer _repeatedTurnRepairer;
    private readonly AIMemoryTextRedactor _memoryTextRedactor;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IUserService _userService;
    private readonly IAIFileUrlProvider? _fileUrlProvider;
    private readonly AIToolCollection? _tools;
    private readonly ProviderSessionState<ConversationSessionState> _sessionState;

    // Not session state: that is serialized and saved, and a recorder lasts only as long as its run.
    private readonly ConditionalWeakTable<AgentSession, AIRunRecorder> _recorders = [];

    internal ConversationChatHistoryProvider(
        IAIConversationRepository repository,
        IAIFileStore fileStore,
        IAIRuntimeContextAccessor runtimeContextAccessor,
        ILogger<ConversationChatHistoryProvider> logger,
        AIRepeatedTurnRepairer repeatedTurnRepairer,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUserService userService,
        AIMemoryTextRedactor memoryTextRedactor,
        IAIFileUrlProvider? fileUrlProvider = null,
        AIToolCollection? tools = null)
    {
        _tools = tools;
        _fileUrlProvider = fileUrlProvider;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _userService = userService;
        _memoryTextRedactor = memoryTextRedactor;
        _repository = repository;
        _fileStore = fileStore;
        _runtimeContextAccessor = runtimeContextAccessor;
        _logger = logger;
        _repeatedTurnRepairer = repeatedTurnRepairer;
        _sessionState = new ProviderSessionState<ConversationSessionState>(
            stateInitializer: _ => new ConversationSessionState(),
            stateKey: typeof(ConversationChatHistoryProvider).FullName!,
            jsonSerializerOptions: AIJsonUtilities.DefaultOptions);
    }

    /// <inheritdoc />
    public override IReadOnlyList<string> StateKeys => [_sessionState.StateKey];

    /// <summary>
    /// Binds a session to a persisted conversation. Called by the host's stream endpoint before the
    /// run so <see cref="ProvideChatHistoryAsync"/>/<see cref="StoreChatHistoryAsync"/> know which
    /// conversation to load/persist. The signed-in backoffice user at this point is stored as the sender of
    /// the run's user messages, whoever owns the conversation by the time the run ends.
    /// </summary>
    public void BindConversation(AgentSession session, Guid conversationId)
    {
        var state = _sessionState.GetOrInitializeState(session);
        state.ConversationId = conversationId;
        // Always overwritten: a restored session still holds the previous run's sender.
        state.SenderUserKey = ActingUserKey;
        state.TurnToContinue = null;
        _sessionState.SaveState(session, state);
    }

    /// <summary>Has what this run produces recorded, so <paramref name="run"/> can save it if it is cut short.</summary>
    internal void RecordRun(AgentSession session, AIConversationRun run)
    {
        var recorder = run.Recorder;
        recorder.HoldsLock = run.HoldsLockAsync;
        recorder.Save = cancellationToken => SaveCutShortRunAsync(recorder, cancellationToken);
        _recorders.AddOrUpdate(session, recorder);
    }

    // What StoreChatHistoryAsync would have stored, for a run MAF never handed to it.
    private async Task SaveCutShortRunAsync(AIRunRecorder recorder, CancellationToken cancellationToken)
    {
        var run = recorder.Run!;
        var (request, response) = AICutShortRun.ToHistory(
            run.RequestMessages,
            recorder.Updates.ToChatResponse().Messages,
            recorder.FinishedCalls,
            keepReplyText: !recorder.HasOutputGuardrails);

        var messages = await ToStoredMessagesAsync(
            run.ConversationId, request, response, run.SenderUserKey, run.AgentId, cancellationToken);
        await StoreAsync(run.ConversationId, messages, cancellationToken);

        // Where an approval the run asked for is recorded; without it the answer would be dropped.
        if (run.Session is { } session && run.SenderUserKey is { } sender)
        {
            var state = await run.Agent.SerializeSessionAsync(session, cancellationToken: cancellationToken);
            await SaveSessionStateAsync(run.ConversationId, sender, state, cancellationToken);
        }
    }

    /// <summary>
    /// Narrows <paramref name="request"/> to what a run accepts from the client (see
    /// <see cref="AIRunRequestFilter"/>), before anything else reads it, and writes the real results of the
    /// sender's frontend tool calls over the stored stand-ins. Returns whether the run has anything to reply to
    /// (when it hasn't, nothing was written), and the user message of an earlier turn it replies to, for
    /// <see cref="ContinueTurn"/>, or null.
    /// </summary>
    internal async Task<(bool HasSomethingToAnswer, string? TurnToContinue)> AcceptFromRequestAsync(
        Guid conversationId,
        Guid ownerUserKey,
        bool senderIsOwner,
        AGUIRunRequest request,
        CancellationToken cancellationToken = default)
    {
        var rows = await _repository.GetMessagesAsync(conversationId, cancellationToken) ?? [];
        var messages = request.Messages?.ToList() ?? [];

        // With no sender known, no stored call is theirs to answer.
        var accepted = AIRunRequestFilter.Accept(
            rows,
            AIStoredMessageMapper.DeserializeReadable(rows),
            ownerUserKey,
            ActingUserKey ?? Guid.Empty,
            senderIsOwner,
            // The memory tools run on the server too, but aren't in the collection.
            name => AIRunSender.IsMemoryTool(name) || _tools?.GetById(name) is not null,
            messages,
            request.Resume?.ToList());

        if (accepted.RowsToUpdate.Count > 0)
        {
            await _repository.RewriteMessagesAsync(conversationId, accepted.RowsToUpdate, [], cancellationToken);
        }

        if (accepted.Messages.Count != messages.Count)
        {
            _logger.LogInformation(
                "Conversation {ConversationId}: {Count} message(s) in the run request were not taken from the client.",
                conversationId,
                messages.Count - accepted.Messages.Count);
        }

        request.Messages = accepted.Messages.ToList();
        request.Resume = accepted.Resume?.ToList();
        return (accepted.HasSomethingToAnswer, accepted.TurnToContinue);
    }

    /// <summary>Has this run's model get the turn started by <paramref name="userMessageId"/> last.</summary>
    internal void ContinueTurn(AgentSession session, string userMessageId)
    {
        var state = _sessionState.GetOrInitializeState(session);
        state.TurnToContinue = userMessageId;
        _sessionState.SaveState(session, state);
    }

    /// <summary>
    /// Sets the sender names on the messages a run echoes back to the client (see
    /// <see cref="AIConversationSnapshotSenders"/>). Names are never added to the history the model gets.
    /// </summary>
    internal async ValueTask NameSnapshotSendersAsync(
        Guid conversationId,
        IReadOnlyList<AGUIMessage> messages,
        CancellationToken cancellationToken = default)
        => await AIConversationSnapshotSenders.NameAsync(
            _repository, _userService, conversationId, ActingUserKey, _fileUrlProvider, messages, cancellationToken);

    private Guid? ActingUserKey => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key;

    /// <summary>
    /// Loads the signed-in user's own MAF session state for this conversation (see
    /// <c>AIConversationEntity.SessionStateJson</c>), or null when their runs have left none.
    /// Used by the host's stream endpoint to restore a run's session via
    /// <c>AIAgent.DeserializeSessionAsync</c> instead of always starting a bare one — session-scoped
    /// decorators (e.g. the tool-approval-response binder) record their own state directly on the
    /// session object rather than in chat history, so a fresh session per HTTP request would otherwise
    /// lose it. Each sender has their own, so nobody's run gets another's approvals or memory list.
    /// </summary>
    public async Task<JsonElement?> GetSessionStateAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        if (ActingUserKey is not { } sender)
        {
            return null;
        }

        var stored = await _repository.GetSessionStateJsonAsync(conversationId, cancellationToken);
        var ownerUserKey = AIConversationSessionStates.IsSingleState(stored)
            ? (await _repository.GetByIdAsync(conversationId, cancellationToken))?.UserKey
            : null;

        return AIConversationSessionStates.Read(stored, sender, ownerUserKey);
    }

    /// <summary>
    /// Persists the signed-in user's MAF session state after a run, so their next request's fresh
    /// session can be restored via <c>AIAgent.DeserializeSessionAsync</c> (see <see cref="GetSessionStateAsync"/>).
    /// </summary>
    public async Task SaveSessionStateAsync(Guid conversationId, JsonElement state, CancellationToken cancellationToken = default)
    {
        if (ActingUserKey is not { } sender)
        {
            return;
        }

        await SaveSessionStateAsync(conversationId, sender, state, cancellationToken);
    }

    private Task SaveSessionStateAsync(Guid conversationId, Guid sender, JsonElement state, CancellationToken cancellationToken)
        => _repository.UpdateSessionStateJsonAsync(
            conversationId,
            (stored, ownerUserKey) => AIConversationSessionStates.Write(stored, sender, state, ownerUserKey),
            cancellationToken);

    /// <summary>
    /// Recovers the original approval requests for the given tool-call <paramref name="callIds"/> from the
    /// conversation's persisted history — so a human-approval resume after a reload can correlate against
    /// the real call rather than a synthesised empty one (B2). Returns only the callIds found, and only
    /// requests from the signed-in user's own runs that are still unanswered, so nobody approves another
    /// person's tool call.
    /// </summary>
    /// <remarks>
    /// Returns the full <see cref="ToolApprovalRequestContent"/> — not just its wrapped tool call — because
    /// its <see cref="ToolApprovalRequestContent.RequestId"/> is FICC's own correlation id (typically
    /// <c>"ficc_" + callId</c>, not the callId itself). <c>Microsoft.Agents.AI</c>'s
    /// <c>ApprovalResponseBindingChatClient</c> matches an inbound <see cref="ToolApprovalResponseContent"/>
    /// against its session-recorded pending requests by that id, silently dropping any response built with
    /// the wrong one — so the resume path must build its response via
    /// <see cref="ToolApprovalRequestContent.CreateResponse(bool, string?)"/> off this recovered request,
    /// not by hand-constructing one from just the callId.
    /// </remarks>
    public async Task<IReadOnlyDictionary<string, ToolApprovalRequestContent>> GetApprovalToolCallsAsync(
        Guid conversationId,
        IReadOnlyCollection<string> callIds,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, ToolApprovalRequestContent>(StringComparer.Ordinal);
        if (conversationId == Guid.Empty || callIds.Count == 0 || ActingUserKey is not { } sender)
        {
            return result;
        }

        var wanted = callIds.ToHashSet(StringComparer.Ordinal);
        foreach (var approval in await ReadApprovalsAsync(conversationId, cancellationToken))
        {
            if (approval.IsOpen && approval.AskerUserKey == sender && wanted.Contains(approval.Request.ToolCall.CallId))
            {
                result[approval.Request.ToolCall.CallId] = approval.Request;
            }
        }

        return result;
    }

    private async Task<List<AIStoredApproval>> ReadApprovalsAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var ownerUserKey = (await _repository.GetByIdAsync(conversationId, cancellationToken))?.UserKey ?? Guid.Empty;
        var rows = await _repository.GetMessagesAsync(conversationId, cancellationToken);
        return AIToolApprovals.Read(rows, AIStoredMessageMapper.DeserializeReadable(rows), ownerUserKey);
    }

    /// <summary>
    /// The signed-in user's open requests in the same stored reply as one of <paramref name="callIds"/>. A run
    /// that answers only some of a reply's calls denies these, and nothing from another reply.
    /// </summary>
    internal async Task<IReadOnlyList<ToolApprovalRequestContent>> GetUnansweredInSameReplyAsync(
        Guid conversationId,
        IReadOnlyCollection<string> callIds,
        CancellationToken cancellationToken = default)
    {
        var own = await GetDanglingApprovalRequestsAsync(conversationId, cancellationToken);
        if (own.Count == 0)
        {
            return own;
        }

        var replies = (await ReadApprovalsAsync(conversationId, cancellationToken))
            .GroupBy(a => a.Row)
            .Where(reply => reply.Any(a => callIds.Contains(a.Request.ToolCall.CallId)))
            .SelectMany(reply => reply.Select(a => a.Request.RequestId))
            .ToHashSet(StringComparer.Ordinal);

        return own.Where(r => replies.Contains(r.RequestId)).ToList();
    }

    /// <summary>
    /// Why one of <paramref name="callIds"/> isn't an open approval request the signed-in user can answer (it
    /// isn't stored, it is another person's, or it is closed), in words for them, or null when they all are.
    /// </summary>
    internal async Task<string?> FindApprovalRefusalAsync(
        Guid conversationId,
        IReadOnlyCollection<string> callIds,
        CancellationToken cancellationToken = default)
    {
        if (callIds.Count == 0)
        {
            return null;
        }

        var open = await GetApprovalToolCallsAsync(conversationId, callIds, cancellationToken);
        var refused = callIds.Where(id => !open.ContainsKey(id)).ToHashSet(StringComparer.Ordinal);
        if (refused.Count == 0)
        {
            return null;
        }

        // Only their own request's reason is theirs to hear.
        var closure = (await ReadApprovalsAsync(conversationId, cancellationToken))
            .Where(a => a.AskerUserKey == ActingUserKey && refused.Contains(a.Request.ToolCall.CallId))
            .Select(a => a.Closure)
            .LastOrDefault(c => c is not null);

        return closure switch
        {
            AIToolApprovalClosure.SameAction =>
                "The same action has already been started since you were asked, so it wasn't run again.",
            AIToolApprovalClosure.Started => "This action was already approved.",
            AIToolApprovalClosure.Denied => "This request was already denied.",
            AIToolApprovalClosure.AccessChanged =>
                "This request was cancelled when your part in the chat changed.",
            _ => "This approval is no longer waiting for you.",
        };
    }

    /// <summary>
    /// Finds the signed-in user's own <see cref="ToolApprovalRequestContent"/>s in the conversation's persisted
    /// history that are still open: no matching <see cref="ToolApprovalResponseContent"/> (matched by
    /// <see cref="ToolApprovalRequestContent.RequestId"/>) and not closed since. Another person's request is
    /// theirs to answer, so it is never returned.
    /// </summary>
    /// <remarks>
    /// A run in which the user moves on without answering denies each one, ahead of what they sent, so the
    /// model sees it settled. A request left open reaches the model as a call that is still waiting (see
    /// <see cref="ProvideChatHistoryAsync"/>), so it never reaches <c>FunctionInvokingChatClient</c>
    /// unanswered, which would throw.
    /// </remarks>
    public async Task<IReadOnlyList<ToolApprovalRequestContent>> GetDanglingApprovalRequestsAsync(
        Guid conversationId, CancellationToken cancellationToken = default)
    {
        if (conversationId == Guid.Empty || ActingUserKey is not { } sender)
        {
            return [];
        }

        // Each becomes a denial in the signed-in user's run, so it is redacted for them first.
        var rows = await _repository.GetMessagesAsync(conversationId, cancellationToken);
        var ownerUserKey = (await _repository.GetByIdAsync(conversationId, cancellationToken))?.UserKey ?? Guid.Empty;
        if (AIMemoryTextRedactor.MayHoldMemoryText(rows))
        {
            rows = await _memoryTextRedactor.RedactAsync(rows, sender, ownerUserKey, cancellationToken);
        }

        return AIToolApprovals.Read(rows, AIStoredMessageMapper.DeserializeReadable(rows), ownerUserKey)
            .Where(a => a.IsOpen && a.AskerUserKey == sender)
            .Select(a => a.Request)
            .ToList();
    }

    /// <summary>
    /// Drops the leading run of <paramref name="candidates"/> that exactly duplicates the tail of this
    /// conversation's persisted history — the read-side counterpart of <see cref="DropAlreadyPersistedTailAsync"/>.
    /// A dropped SSE connection can leave the client's own "already sent" boundary stale, so it resends
    /// content the server already holds as if it were new. Left in place, MAF's bound
    /// <c>ChatHistoryProvider.InvokingCoreAsync</c> unconditionally concatenates
    /// <see cref="ProvideChatHistoryAsync"/>'s persisted copy ahead of whatever is passed to the run, so
    /// the model ends up seeing the same tool call (and result) twice — a real provider rejects that
    /// outright (Anthropic: "tool_use ids must be unique") (umbraco/Umbraco.AI#375). After that drop it
    /// runs the resent-turn merge (<see cref="AIResentTurnMerger"/>) and writes the real tool results over the stored
    /// stand-ins before returning. The stored rows are deserialized once for both steps. A comparison that finds no
    /// overlap returns <paramref name="candidates"/> untouched. A failed rewrite propagates and fails the run: the
    /// write is transactional, so the stored chat is left unchanged.
    /// </summary>
    internal async Task<IReadOnlyList<ChatMessage>> DropAlreadyPersistedLeadingMessagesAsync(
        Guid conversationId,
        IReadOnlyList<ChatMessage> candidates,
        CancellationToken cancellationToken = default)
    {
        if (conversationId == Guid.Empty || candidates.Count == 0)
        {
            return candidates;
        }

        var rows = await _repository.GetMessagesAsync(conversationId, cancellationToken);
        var readable = AIStoredMessageMapper.DeserializeReadable(rows);
        var remaining = DropDuplicatedTail(conversationId, readable, candidates);

        return await MergeResentTurnAsync(conversationId, rows, readable, remaining, cancellationToken);
    }

    /// <summary>The #375 drop: removes the leading run of <paramref name="candidates"/> that repeats the stored tail.</summary>
    private IReadOnlyList<ChatMessage> DropDuplicatedTail(
        Guid conversationId,
        IReadOnlyList<(int Row, ChatMessage Message)> stored,
        IReadOnlyList<ChatMessage> candidates)
    {
        var maxOverlap = Math.Min(candidates.Count, stored.Count);

        for (var overlap = maxOverlap; overlap > 0; overlap--)
        {
            var isDuplicateTail = true;
            for (var i = 0; i < overlap; i++)
            {
                if (!IsSameMessage(candidates[i], stored[stored.Count - overlap + i].Message))
                {
                    isDuplicateTail = false;
                    break;
                }
            }

            if (!isDuplicateTail)
            {
                continue;
            }

            _logger.LogInformation(
                "Conversation {ConversationId}: dropped {Count} client-resent message(s) that duplicated " +
                "already-persisted history before sending this turn to the model (umbraco/Umbraco.AI#375).",
                conversationId,
                overlap);

            return candidates.Skip(overlap).ToList();
        }

        return candidates;
    }

    /// <summary>
    /// Merges a resent frontend-tool turn into the stored one (see <see cref="AIResentTurnMerger"/>) and writes
    /// the real tool results over the stored stand-ins <em>before</em> returning, so the history
    /// <see cref="ProvideChatHistoryAsync"/> loads next already holds them. No write and no log when nothing merged.
    /// </summary>
    private async Task<IReadOnlyList<ChatMessage>> MergeResentTurnAsync(
        Guid conversationId,
        IReadOnlyList<AIMessage> rows,
        IReadOnlyList<(int Row, ChatMessage Message)> readable,
        IReadOnlyList<ChatMessage> candidates,
        CancellationToken cancellationToken)
    {
        if (candidates.Count == 0)
        {
            return candidates;
        }

        var merge = AIResentTurnMerger.MergeResentTurn(rows, readable, candidates);

        if (merge.RowsToUpdate.Count == 0 && merge.Candidates.SequenceEqual(candidates))
        {
            return candidates;
        }

        if (merge.RowsToUpdate.Count > 0)
        {
            await _repository.RewriteMessagesAsync(conversationId, merge.RowsToUpdate, [], cancellationToken);
        }

        _logger.LogInformation(
            "Conversation {ConversationId}: merged a resent frontend-tool turn: dropped {Dropped} resent message(s) " +
            "and replaced {Replaced} stored tool result(s) with the real result.",
            conversationId,
            candidates.Count - merge.Candidates.Count,
            merge.RowsToUpdate.Count);

        return merge.Candidates;
    }

    /// <summary>
    /// Resolves the <see cref="ChatMessage.MessageId"/> of the last message durably persisted for this
    /// conversation, or null when nothing is persisted yet. Called once a turn has finished (success or
    /// interrupt) so the client can be told the true persisted boundary on <c>RUN_FINISHED</c> — see
    /// <see cref="AIConversationPersistenceSync.ResolveLastPersistedMessageId"/> (umbraco/Umbraco.AI#375).
    /// </summary>
    public async Task<string?> GetLastPersistedMessageIdAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        if (conversationId == Guid.Empty)
        {
            return null;
        }

        var messages = await LoadDeserializedMessagesAsync(conversationId, cancellationToken);
        return messages.Count == 0 ? null : messages[^1].MessageId;
    }

    /// <summary>
    /// Prefers matching by <see cref="ChatMessage.MessageId"/> when both sides have one recorded — the
    /// precise signal, since two genuinely different messages that happen to share identical text (the
    /// user replying "ok" twice) still carry different ids. Falls back to same role + identical
    /// serialized content (<see cref="AIJsonUtilities.DefaultOptions"/>, matching how each message was
    /// persisted) when either side has no id.
    /// </summary>
    private static bool IsSameMessage(ChatMessage candidate, ChatMessage stored)
    {
        if (!string.IsNullOrEmpty(candidate.MessageId) && !string.IsNullOrEmpty(stored.MessageId))
        {
            return string.Equals(candidate.MessageId, stored.MessageId, StringComparison.Ordinal);
        }

        return candidate.Role == stored.Role &&
            string.Equals(
                AIStoredMessageMapper.Serialize(candidate),
                AIStoredMessageMapper.Serialize(stored),
                StringComparison.Ordinal);
    }

    /// <inheritdoc />
    protected override async ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(
        InvokingContext context,
        CancellationToken cancellationToken = default)
    {
        var state = _sessionState.GetOrInitializeState(context.Session);
        var conversationId = state.ConversationId;
        if (conversationId == Guid.Empty)
        {
            return [];
        }

        _recorders.TryGetValue(context.Session!, out var recorder);
        if (recorder is not null)
        {
            recorder.Start(new AIRecordedRun(
                context.Agent,
                context.Session,
                conversationId,
                state.SenderUserKey,
                RunningAgentId,
                context.RequestMessages.ToList()));
            _runtimeContextAccessor.Context?.SetValue(AIRunRecorder.ContextKey, recorder);
        }

        // Repair first so the model never sees an old chat's repeated turn; the repairer hands back the rows it loaded.
        var history = await _repeatedTurnRepairer.RepairRepeatedTurnsAsync(conversationId, cancellationToken);

        if (recorder is not null)
        {
            // From the stored arguments, before any are blanked, so the same action is recognised.
            var approvals = new AIRunApprovals(
                history.Readable.Select(r => r.Message).ToList(), context.RequestMessages.ToList());
            if (approvals.Denials.Count > 0)
            {
                await _repository.CloseApprovalRequestsAsync(conversationId, approvals.Denials, cancellationToken);
            }

            recorder.ToolStarting = (call, token) => CloseApprovalsAsync(conversationId, recorder, approvals, call, token);
        }

        var messages = await ReadableByAsync(conversationId, history, state.SenderUserKey, cancellationToken);
        if (state.TurnToContinue is { } turn)
        {
            messages = MoveTurnToEnd(messages, turn);
        }

        messages = AIToolApprovals.ToModelHistory(messages, context.RequestMessages);

        var rehydrated = new List<ChatMessage>(messages.Count);
        foreach (var chatMessage in messages)
        {
            rehydrated.Add(await RehydrateAttachmentsAsync(conversationId, chatMessage, cancellationToken));
        }

        return rehydrated;
    }

    // Written before the tool runs, so it holds however the run ends. Throwing keeps the tool from running.
    private async Task CloseApprovalsAsync(
        Guid conversationId,
        AIRunRecorder recorder,
        AIRunApprovals approvals,
        FunctionCallContent call,
        CancellationToken cancellationToken)
    {
        var closures = approvals.ClosedBy(call);
        if (closures.Count == 0)
        {
            return;
        }

        if (recorder.HoldsLock is { } holdsLock && !await holdsLock(cancellationToken))
        {
            throw new InvalidOperationException(
                $"The run no longer holds conversation '{conversationId}', so the approved tool was not run.");
        }

        var closed = await _repository.CloseApprovalRequestsAsync(conversationId, closures, cancellationToken);
        if (closures.Any(c => c.Value == AIToolApprovalClosure.Started && !closed.Contains(c.Key)))
        {
            throw new InvalidOperationException(
                $"The approval in conversation '{conversationId}' is no longer open, so the tool was not run.");
        }
    }

    // Only for the model: the stored order stays, as snapshot shares are cut off by it.
    private static List<ChatMessage> MoveTurnToEnd(List<ChatMessage> messages, string userMessageId)
    {
        var start = messages.FindLastIndex(m => m.Role == ChatRole.User && m.MessageId == userMessageId);
        if (start < 0)
        {
            return messages;
        }

        var end = messages.FindIndex(start + 1, m => m.Role == ChatRole.User && !string.IsNullOrEmpty(m.MessageId));
        if (end < 0)
        {
            return messages;
        }

        return [.. messages[..start], .. messages[end..], .. messages[start..end]];
    }

    // The history the sender's model gets: memory text they may not see is blanked, as when they read the chat.
    private async Task<List<ChatMessage>> ReadableByAsync(
        Guid conversationId,
        AIRepeatedTurnRepairer.RepairedHistory history,
        Guid? senderUserKey,
        CancellationToken cancellationToken)
    {
        if (!AIMemoryTextRedactor.MayHoldMemoryText(history.Rows))
        {
            return history.Readable.Select(r => r.Message).ToList();
        }

        var ownerUserKey = (await _repository.GetByIdAsync(conversationId, cancellationToken))?.UserKey ?? Guid.Empty;

        // With no sender known, nothing personal or held is theirs to see.
        var rows = await _memoryTextRedactor.RedactAsync(
            history.Rows, senderUserKey ?? Guid.Empty, ownerUserKey, cancellationToken);

        // Only what could be read before redaction: an emptied unreadable row stays out.
        return history.Readable
            .Select(r => ReferenceEquals(rows[r.Row], history.Rows[r.Row])
                ? r.Message
                : AIStoredMessageMapper.TryDeserialize(rows[r.Row].ContentJson)!)
            .ToList();
    }

    /// <summary>
    /// Loads a conversation's persisted messages and deserializes each one, skipping any that can't be
    /// re-materialized (e.g. a custom <see cref="AIContent"/> type that was later uninstalled) so a
    /// single bad message doesn't fail the whole load (interrogation S14). Shared by every read path
    /// below that needs the conversation's raw message content — attachment rehydration, if needed, is
    /// each caller's own concern (only <see cref="ProvideChatHistoryAsync"/> needs it).
    /// </summary>
    private async Task<IReadOnlyList<ChatMessage>> LoadDeserializedMessagesAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var stored = await _repository.GetMessagesAsync(conversationId, cancellationToken);
        return DeserializeRows(stored);
    }

    private static List<ChatMessage> DeserializeRows(IReadOnlyList<AIMessage> rows)
    {
        var messages = new List<ChatMessage>(rows.Count);
        foreach (var row in rows)
        {
            var chatMessage = AIStoredMessageMapper.TryDeserialize(row.ContentJson);
            if (chatMessage is not null)
            {
                messages.Add(chatMessage);
            }
        }

        return messages;
    }

    /// <summary>
    /// Resolves any file-store reference in <paramref name="message"/>'s content back into real bytes,
    /// so the model sees the same attachment it was given the turn it was uploaded. A reference whose
    /// file is gone (an operational cleanup edge case) is replaced with a placeholder instead of failing
    /// the whole turn — the rest of the message is still meaningful without it.
    /// </summary>
    internal async Task<ChatMessage> RehydrateAttachmentsAsync(Guid conversationId, ChatMessage message, CancellationToken cancellationToken = default)
    {
        List<AIContent>? rehydrated = null;

        for (var i = 0; i < message.Contents.Count; i++)
        {
            if (message.Contents[i] is not UriContent { AdditionalProperties: { } properties } reference ||
                !properties.TryGetValue(AIFileContentMarker.FileIdPropertyKey, out var value) ||
                !AIFileContentMarker.TryGetFileId(value, out var fileId))
            {
                continue;
            }

            rehydrated ??= new List<AIContent>(message.Contents);

            var storedFile = await _fileStore.ResolveAsync(conversationId.ToString(), fileId, cancellationToken);
            rehydrated[i] = storedFile is not null
                ? new DataContent(storedFile.Data, storedFile.MimeType) { Name = storedFile.Filename }
                : new TextContent(MissingAttachmentPlaceholder);
        }

        if (rehydrated is null)
        {
            return message;
        }

        return new ChatMessage(message.Role, rehydrated)
        {
            AuthorName = message.AuthorName,
            CreatedAt = message.CreatedAt,
            MessageId = message.MessageId,
            AdditionalProperties = message.AdditionalProperties,
            RawRepresentation = message.RawRepresentation,
        };
    }

    /// <inheritdoc />
    protected override async ValueTask StoreChatHistoryAsync(
        InvokedContext context,
        CancellationToken cancellationToken = default)
    {
        var state = _sessionState.GetOrInitializeState(context.Session);
        var conversationId = state.ConversationId;
        if (conversationId == Guid.Empty)
        {
            // No conversation bound to this run (e.g. a non-persisted surface) — nothing to store.
            return;
        }

        var newMessages = await ToStoredMessagesAsync(conversationId, context.RequestMessages, context.ResponseMessages, state.SenderUserKey, cancellationToken);
        await StoreAsync(conversationId, newMessages, cancellationToken);

        if (context.Session is { } session && _recorders.TryGetValue(session, out var recorder))
        {
            recorder.Stored();
        }
    }

    private async Task StoreAsync(Guid conversationId, IReadOnlyList<AIMessage> newMessages, CancellationToken cancellationToken)
    {
        if (newMessages.Count == 0)
        {
            return;
        }

        // Defence in depth against a client bug that re-uploads already-persisted messages as "new"
        // (the client keeps its own not-yet-persisted boundary and a corrupted one re-sends a prefix
        // the server already holds — see the Copilot Workspace's server-persisted conversation
        // strategy). Drop that duplicate prefix here so a client-side bug can't double-write history.
        newMessages = await DropAlreadyPersistedTailAsync(conversationId, newMessages, cancellationToken);
        if (newMessages.Count == 0)
        {
            return;
        }

        await _repository.AddMessagesAsync(conversationId, newMessages, cancellationToken);
    }

    /// <summary>
    /// Drops the leading run of <paramref name="candidates"/> that exactly duplicates the tail of what's
    /// already stored for <paramref name="conversationId"/> — same role and same content, in sequence.
    /// Never throws: a comparison that finds no overlap just leaves <paramref name="candidates"/>
    /// untouched, so a false negative here costs a duplicate row rather than a failed run. Logs at
    /// information level so a drop is diagnosable rather than silently disappearing.
    /// Among the rest, a resent copy of a stored user message keeps that message's sender (see
    /// <see cref="AIStoredUserMessages"/>), so a person is never credited with someone else's words.
    /// </summary>
    internal async Task<IReadOnlyList<AIMessage>> DropAlreadyPersistedTailAsync(
        Guid conversationId,
        IReadOnlyList<AIMessage> candidates,
        CancellationToken cancellationToken = default)
    {
        // Read before the messages: a hand-over in between fills in the old owner on the rows, so a row still
        // without a sender belongs to the owner read here.
        var ownerUserKey = (await _repository.GetByIdAsync(conversationId, cancellationToken))?.UserKey;
        var stored = await _repository.GetMessagesAsync(conversationId, cancellationToken);
        var maxOverlap = Math.Min(candidates.Count, stored.Count);

        for (var overlap = maxOverlap; overlap > 0; overlap--)
        {
            var isDuplicateTail = true;
            for (var i = 0; i < overlap; i++)
            {
                if (!IsSameContent(candidates[i], stored[stored.Count - overlap + i]))
                {
                    isDuplicateTail = false;
                    break;
                }
            }

            if (!isDuplicateTail)
            {
                continue;
            }

            _logger.LogInformation(
                "Conversation {ConversationId}: dropped {Count} message(s) that duplicated the tail of " +
                "the stored transcript before persisting a new turn (the client re-sent already-persisted " +
                "messages as new).",
                conversationId,
                overlap);

            return KeepStoredSenders(stored, ownerUserKey, candidates.Skip(overlap));
        }

        return KeepStoredSenders(stored, ownerUserKey, candidates);
    }

    private static List<AIMessage> KeepStoredSenders(
        IReadOnlyList<AIMessage> stored,
        Guid? ownerUserKey,
        IEnumerable<AIMessage> candidates)
    {
        var storedUsers = new AIStoredUserMessages(stored);
        var result = candidates.ToList();

        foreach (var candidate in result.Where(c => c.Role == ChatRole.User.Value))
        {
            if (AIStoredMessageMapper.TryDeserialize(candidate.ContentJson) is { } message
                && storedUsers.Find(message) is { } row)
            {
                // A row from before sharing has no sender, so it is the owner's.
                candidate.SenderUserKey = row.SenderUserKey ?? ownerUserKey ?? candidate.SenderUserKey;
            }
        }

        return result;
    }

    /// <summary>
    /// Prefers matching by the client-issued <see cref="ChatMessage.MessageId"/> (carried into
    /// <see cref="AIMessage.ContentJson"/> by <see cref="ToDomainAsync"/> since it's just another
    /// property on the serialized <see cref="ChatMessage"/>) when both sides have one recorded. This is
    /// the precise signal — two genuinely different messages that happen to share identical text (the
    /// user replying "ok" twice in a row, say) still carry different ids, so they're never mistaken for
    /// a re-send the way pure content-equality would. Falls back to same role + identical serialized
    /// content when either side has no id — a row stored before
    /// <see cref="Umbraco.AI.Agent.Core.AGUI.AGUIMessageConverter"/> began setting it, or a response
    /// message the model itself never assigned one to.
    /// </summary>
    private static bool IsSameContent(AIMessage candidate, AIMessage stored)
    {
        var candidateMessageId = AIStoredMessageMapper.TryDeserialize(candidate.ContentJson)?.MessageId;
        var storedMessageId = AIStoredMessageMapper.TryDeserialize(stored.ContentJson)?.MessageId;
        if (!string.IsNullOrEmpty(candidateMessageId) && !string.IsNullOrEmpty(storedMessageId))
        {
            return string.Equals(candidateMessageId, storedMessageId, StringComparison.Ordinal);
        }

        return string.Equals(candidate.Role, stored.Role, StringComparison.Ordinal) &&
            string.Equals(candidate.ContentJson, stored.ContentJson, StringComparison.Ordinal);
    }

    /// <summary>
    /// Selects what a finished run contributes to the durable history. The base <c>InvokedCoreAsync</c> has
    /// already filtered out messages that came from <see cref="ProvideChatHistoryAsync"/>, so the request
    /// messages here are only genuinely new inbound ones.
    /// </summary>
    /// <remarks>
    /// System messages are deliberately dropped. The runtime context (current user, section, serialized
    /// entity, editing guidance) is injected fresh into every run by the agent layer, so storing it would
    /// append an identical block per turn and replay every one of them back to the model on the next turn —
    /// token cost growing with the square of the turn count. Worse, a stored block is a snapshot of the
    /// moment it was written, so an old section/entity context would be replayed alongside, and could
    /// contradict, the current one. Nothing is lost by dropping them: every contributor to that block is
    /// re-derived on the next run either way.
    /// </remarks>
    internal Task<IReadOnlyList<AIMessage>> ToStoredMessagesAsync(
        Guid conversationId,
        IEnumerable<ChatMessage> requestMessages,
        IEnumerable<ChatMessage>? responseMessages,
        Guid? senderUserKey = null,
        CancellationToken cancellationToken = default)
        => ToStoredMessagesAsync(
            conversationId, requestMessages, responseMessages, senderUserKey, RunningAgentId, cancellationToken);

    private async Task<IReadOnlyList<AIMessage>> ToStoredMessagesAsync(
        Guid conversationId,
        IEnumerable<ChatMessage> requestMessages,
        IEnumerable<ChatMessage>? responseMessages,
        Guid? senderUserKey,
        Guid? agentId,
        CancellationToken cancellationToken)
    {
        var toStore = requestMessages
            .Where(m => m.Role != ChatRole.System)
            .Concat(responseMessages ?? [])
            .ToList();

        // Before anything is split up: which results could be a memory tool's shows only from the whole run.
        AIRunSender.Stamp(toStore, senderUserKey ?? Guid.Empty);

        var result = new List<AIMessage>();
        foreach (var message in toStore)
        {
            result.Add(await ToDomainAsync(conversationId, message, senderUserKey, agentId, cancellationToken));
        }

        return result;
    }

    private async Task<AIMessage> ToDomainAsync(
        Guid conversationId,
        ChatMessage message,
        Guid? senderUserKey,
        Guid? agentId,
        CancellationToken cancellationToken)
    {
        var storable = await StripAttachmentsAsync(conversationId, message, cancellationToken);

        // The sender is the column below. A name on the message would be replayed to the model provider.
        if (storable.Role == ChatRole.User && storable.AuthorName is not null)
        {
            storable = AIStoredMessageMapper.WithContents(storable, storable.Contents);
            storable.AuthorName = null;
        }

        return new AIMessage
        {
            Role = storable.Role.Value,
            ContentJson = AIStoredMessageMapper.Serialize(storable),
            ContentText = storable.Text,
            SchemaVersion = 2,
            AgentId = storable.Role == ChatRole.Assistant ? agentId : null,
            SenderUserKey = storable.Role == ChatRole.User ? senderUserKey : null,
        };
    }

    /// <summary>
    /// The agent currently running, read from the run's runtime context (set by
    /// <c>Umbraco.AI.Agent.Core.Chat.ScopedAIAgent</c> via <see cref="AgentConstants.ContextKeys.AgentId"/>),
    /// or null when no scope is active or the key was never set (e.g. a test calling
    /// <see cref="ToStoredMessagesAsync"/> directly). Uses <see cref="AIRuntimeContext.TryGetValue{T}"/>
    /// rather than <c>GetValue</c> so a missing key reports null instead of <see cref="Guid.Empty"/> — the
    /// data bag's <c>Guid</c> entry, if absent, must never be mistaken for a real (if degenerate) agent id.
    /// </summary>
    private Guid? RunningAgentId
    {
        get
        {
            var context = _runtimeContextAccessor.Context;
            return context is not null && context.TryGetValue<Guid>(AgentConstants.ContextKeys.AgentId, out var agentId)
                ? agentId
                : null;
        }
    }

    /// <summary>
    /// Replaces each <see cref="DataContent"/> part with a small <see cref="UriContent"/> reference
    /// before this message is serialized to <see cref="AIMessage.ContentJson"/>, so the durable record
    /// never carries a second copy of bytes the file store already owns. A part not already tagged with
    /// a file id (built outside the normal upload pipeline, say) is stored now — this keeps "the database
    /// never holds embedded file bytes" true with no exceptions, not just true for the common case.
    /// </summary>
    private async Task<ChatMessage> StripAttachmentsAsync(Guid conversationId, ChatMessage message, CancellationToken cancellationToken)
    {
        List<AIContent>? stripped = null;

        for (var i = 0; i < message.Contents.Count; i++)
        {
            if (message.Contents[i] is not DataContent data)
            {
                continue;
            }

            stripped ??= new List<AIContent>(message.Contents);

            string? fileId = data.AdditionalProperties?.TryGetValue(AIFileContentMarker.FileIdPropertyKey, out var existing) is true
                && AIFileContentMarker.TryGetFileId(existing, out var existingFileId)
                ? existingFileId
                : null;
            fileId ??= await _fileStore.StoreAsync(conversationId.ToString(), data.Data.ToArray(), data.MediaType, data.Name, cancellationToken);

            var properties = new AdditionalPropertiesDictionary
            {
                [AIFileContentMarker.FileIdPropertyKey] = fileId
            };
            if (!string.IsNullOrEmpty(data.Name))
            {
                // For a reader of the stored chat, who has no file to take the name from.
                properties[AttachmentNamePropertyKey] = data.Name;
            }

            stripped[i] = new UriContent(new Uri($"urn:umbraco-ai-agent-file:{fileId}"), data.MediaType)
            {
                AdditionalProperties = properties
            };
        }

        if (stripped is null)
        {
            return message;
        }

        return AIStoredMessageMapper.WithContents(message, stripped);
    }
}
