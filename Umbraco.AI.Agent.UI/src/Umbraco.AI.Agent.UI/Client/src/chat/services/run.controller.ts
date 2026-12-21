import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { BehaviorSubject, Subscription, distinctUntilChanged, map } from "rxjs";
import { UaiFrontendToolExecutor, type UaiFrontendToolResult, type UaiFrontendToolStatusUpdate } from "./frontend-tool.executor.js";
import { UaiInterruptHandlerRegistry } from "./interrupt-handler.registry.js";
import { UaiToolExecutionHandler } from "./handlers/tool-execution.handler.js";
import type { UaiToolRendererManager } from "./tool-renderer.manager.js";
import type { UaiFrontendToolManager } from "./frontend-tool.manager.js";
import type { UaiInterruptHandler, UaiInterruptContext } from "./interrupt.types.js";
import type UaiHitlContext from "./hitl.context.js";
import type {
    UaiAgentState,
    UaiChatMessage,
    UaiInterruptInfo,
    UaiToolCallInfo,
    UaiToolCallStatus,
    UaiAgentItem,
    UaiInputContent,
} from "../types/index.js";
import { safeParseJson } from "../utils/json.js";
import type { UaiAgentClient } from "@umbraco-ai/agent";
import { UaiClientOwnedConversationStrategy, type UaiConversationStrategy } from "./conversation-strategy.js";

/**
 * Configuration for the run controller.
 * Surfaces inject their tool infrastructure and interrupt handlers.
 */
export interface UaiRunControllerConfig {
    /** Tool renderer manager for manifest/element lookup */
    toolRendererManager: UaiToolRendererManager;
    /** Optional frontend tool manager -- surfaces that support frontend tools inject this */
    frontendToolManager?: UaiFrontendToolManager;
    /** Interrupt handlers to register */
    interruptHandlers: UaiInterruptHandler[];
    /**
     * Optional conversation strategy (transport + history ownership). Defaults to
     * {@link UaiClientOwnedConversationStrategy} — the client accumulates history and re-sends it to
     * the agent-keyed endpoint. Server-persisted surfaces (Copilot Workspace) inject their own.
     */
    conversationStrategy?: UaiConversationStrategy;
    /**
     * Optional request-context collector. When set, the context is collected again before every
     * follow-up run (frontend tool resume, approval resume, regenerate), so a run that follows a
     * frontend tool sees the entity as that tool left it, not as it was when the user sent the message.
     */
    collectContext?: () => Promise<Array<{ description: string; value: string }>>;
}

/**
 * Shared run controller for managing AG-UI client lifecycle, chat state, and streaming.
 *
 * Refactored from UaiCopilotRunController to accept tool configuration as optional injection.
 * - Copilot creates with frontendToolManager set + UaiToolExecutionHandler
 * - Chat initially creates without frontendToolManager (server-side tools only)
 */
export class UaiRunController extends UmbControllerBase {
    #toolRendererManager: UaiToolRendererManager;
    #frontendToolManager?: UaiFrontendToolManager;
    #toolExecutor?: UaiFrontendToolExecutor;
    #client?: UaiAgentClient;
    #agent?: UaiAgentItem;
    #currentToolCalls: UaiToolCallInfo[] = [];
    #subscriptions: Subscription[] = [];
    #handlerRegistry = new UaiInterruptHandlerRegistry();
    #strategy: UaiConversationStrategy;
    #collectContext?: () => Promise<Array<{ description: string; value: string }>>;

    /** ID of the assistant message currently being streamed */
    #currentAssistantMessageId: string | null = null;

    /** Tracks whether a RUN_ERROR was already handled for the current run */
    #errorHandled = false;

    /** Messages shown in the chat but never sent to the agent: a blocked turn and its notice (#712). */
    #localOnlyMessageIds = new Set<string>();

    /**
     * The user message the current run answers, when nothing of that run is stored yet. A guardrail block
     * keeps it and everything after it local. Null for a resumed run, whose question is already stored.
     */
    #runStartMessageId: string | null = null;

    #messages = new BehaviorSubject<UaiChatMessage[]>([]);
    readonly messages$ = this.#messages.asObservable();

    #streamingContent = new BehaviorSubject<string>("");
    readonly streamingContent$ = this.#streamingContent.asObservable();

    #agentState = new BehaviorSubject<UaiAgentState | undefined>(undefined);
    readonly agentState$ = this.#agentState.asObservable();
    // Only emit when running actually flips: abortRun() re-pushes `undefined` even when nothing is in
    // flight, and a consumer that reacts to "stopped" by aborting again would otherwise recurse.
    readonly isRunning$ = this.agentState$.pipe(
        map((state) => state !== undefined),
        distinctUntilChanged(),
    );

    #resolvedAgent = new BehaviorSubject<
        { agentId: string; agentName: string; agentAlias: string; selectorId?: string; reason?: string | null } | undefined
    >(undefined);
    readonly resolvedAgent$ = this.#resolvedAgent.asObservable();

    /** Expose tool renderer manager for context provision */
    get toolRendererManager(): UaiToolRendererManager {
        return this.#toolRendererManager;
    }

    constructor(host: UmbControllerHost, hitlContext: UaiHitlContext, config: UaiRunControllerConfig) {
        super(host);
        this.#toolRendererManager = config.toolRendererManager;
        this.#frontendToolManager = config.frontendToolManager;
        this.#strategy = config.conversationStrategy ?? new UaiClientOwnedConversationStrategy();
        this.#collectContext = config.collectContext;

        // Create frontend tool executor if frontend tools are available
        if (this.#frontendToolManager) {
            this.#toolExecutor = new UaiFrontendToolExecutor(
                this.#toolRendererManager,
                this.#frontendToolManager,
                hitlContext,
            );
            this.#subscriptions.push(
                this.#toolExecutor.results$.subscribe((result) => this.#handleToolResult(result)),
                this.#toolExecutor.statusUpdates$.subscribe((update) => this.#handleToolStatusUpdate(update)),
            );
        }

        // Register interrupt handlers
        // Auto-register tool execution handler when frontend tools are available
        // (it needs the executor created above, so it can't be passed in via config)
        this.#handlerRegistry.clear();
        const handlers: UaiInterruptHandler[] = [];
        if (this.#frontendToolManager && this.#toolExecutor) {
            handlers.push(new UaiToolExecutionHandler(this.#frontendToolManager, this.#toolExecutor));
        }
        handlers.push(...config.interruptHandlers);
        this.#handlerRegistry.registerAll(handlers);
    }

    override destroy(): void {
        super.destroy();
        this.#subscriptions.forEach((sub) => sub.unsubscribe());
    }

    setAgent(agent: UaiAgentItem): void {
        if (this.#agent?.id === agent.id) return;
        this.#agent = agent;
        this.#createClient();
        // Preserve the conversation across an agent switch — the thread belongs to the topic/item,
        // not the agent, so switching who answers continues the same discussion. Only transient run
        // state is cleared so the next turn starts cleanly.
        this.#streamingContent.next("");
        this.#agentState.next(undefined);
        this.#currentToolCalls = [];
        this.#currentAssistantMessageId = null;
        this.#resolvedAgent.next(undefined);
    }

    /** Context items to include in the next request */
    #pendingContext: Array<{ description: string; value: string }> = [];

    /**
     * Cancels the current turn: a user message or a regenerate, and every run resumed from it. Aborted by
     * {@link abortRun}; its signal reaches the request, context collection, frontend tools and approval
     * cards, so nothing carries on after Cancel (#692).
     */
    #turnAbort?: AbortController;

    /** Starts a new turn, with a fresh signal for everything that belongs to it. */
    #startTurn(): AbortSignal {
        // A new turn leaves behind any approvals still waiting for an answer from the previous one.
        this.#approvalBatch = undefined;
        this.#turnAbort = new AbortController();
        return this.#turnAbort.signal;
    }

    /**
     * Re-collects the request context before a follow-up run. Resending the context captured with the
     * user's message would show the model the values from before its own frontend tool edits, and it
     * then applies them again (#688). On failure the previous context is resent, as before.
     *
     * Callers only await this when a collector is set, so surfaces without one still send in the same
     * tick. Returns `false` if the run was aborted while collecting, in which case nothing is sent.
     */
    async #refreshPendingContext(): Promise<boolean> {
        if (!this.#collectContext) return true;
        const signal = this.#turnAbort?.signal;
        try {
            this.#pendingContext = await this.#collectContext();
        } catch (error) {
            console.error("Could not refresh the request context; resending the previous one.", error);
        }
        return !signal?.aborted;
    }

    /**
     * The previously-resolved agent ID to send as `forwardedProps.previousAgentId`, when the
     * current agent is `auto` and a pick already exists. Explicit (non-`auto`) agents never
     * send one.
     */
    #previousAgentIdForRequest(): string | undefined {
        if (this.#agent?.id !== "auto") return undefined;
        return this.#resolvedAgent.value?.agentId;
    }

    sendUserMessage(content: string, context?: Array<{ description: string; value: string }>, contentParts?: UaiInputContent[]): void {
        if (!this.#client || (!content.trim() && !contentParts?.length)) return;

        this.#pendingContext = context ?? [];
        this.#errorHandled = false;

        const userMessage: UaiChatMessage = {
            id: crypto.randomUUID(),
            role: "user",
            content,
            contentParts,
            timestamp: new Date(),
        };

        const nextMessages = [...this.#messages.value, userMessage];
        this.#messages.next(nextMessages);
        this.#runStartMessageId = userMessage.id;
        this.#agentState.next({ status: "thinking" });
        const signal = this.#startTurn();

        const frontendTools = this.#frontendToolManager?.frontendTools ?? [];
        this.#client.sendMessage(
            this.#outbound(nextMessages),
            frontendTools,
            this.#pendingContext,
            undefined,
            this.#previousAgentIdForRequest(),
            signal,
        );
    }

    /** Starting a new conversation discards the previous auto-selection pick. */
    resetConversation(): void {
        this.#messages.next([]);
        this.#localOnlyMessageIds.clear();
        this.#runStartMessageId = null;
        this.#approvalBatch = undefined;
        this.#streamingContent.next("");
        this.#agentState.next(undefined);
        this.#currentToolCalls = [];
        this.#currentAssistantMessageId = null;
        this.#resolvedAgent.next(undefined);
    }

    /** Snapshot of the current conversation messages. */
    get messages(): UaiChatMessage[] {
        return this.#messages.value;
    }

    /** Synchronous snapshot of {@link isRunning$} -- a turn (including an open interrupt) is in flight. */
    get isRunning(): boolean {
        return this.#agentState.value !== undefined;
    }

    abortRun(): void {
        if (!this.#client) return;

        // Only a cancel of a run in flight counts. Closing the panel calls this while idle, and a backend
        // approval left waiting across that must still resume when it's answered.
        const wasRunning = this.isRunning;
        if (wasRunning) this.#turnAbort?.abort();
        this.#client.reset();
        this.#streamingContent.next("");

        // A tool call that was still unanswered when the run was aborted (e.g. the user hit Cancel, or
        // the copilot rebound to a different entity, while a tool-call interrupt or its approval card was
        // open) never got a matching tool-result message. Left as-is, the next turn resends that tool_use
        // with nothing after it, which providers reject outright (#381, #692). Not while idle: a waiting
        // backend approval is answered later.
        if (wasRunning) this.#reconcileAbortedToolCalls();

        this.#agentState.next(undefined);
        this.#currentToolCalls = [];
        this.#currentAssistantMessageId = null;
        // Deliberately NOT clearing #resolvedAgent here. The conversation is still live after
        // an abort -- only resetConversation() should forget the previous auto-selection pick,
        // so the next turn keeps sending previousAgentId and sticky doesn't lose its memory.
    }

    /**
     * Marks every tool call without a result as aborted and appends a matching result. Read from the
     * messages, not #currentToolCalls: a run that paused for a frontend tool has already cleared that.
     */
    #reconcileAbortedToolCalls(): void {
        const answered = new Set(
            this.#messages.value.filter((msg) => msg.role === "tool").map((msg) => msg.toolCallId),
        );
        const unresolved = this.#messages.value.flatMap((msg) =>
            msg.role === "assistant" ? (msg.toolCalls ?? []).filter((tc) => !answered.has(tc.id)) : [],
        );
        if (unresolved.length === 0) return;

        const unresolvedIds = new Set(unresolved.map((tc) => tc.id));

        const updated = this.#messages.value.map((msg) => {
            if (msg.role === "assistant" && msg.toolCalls?.some((tc) => unresolvedIds.has(tc.id))) {
                return {
                    ...msg,
                    toolCalls: msg.toolCalls.map((tc) =>
                        unresolvedIds.has(tc.id) ? { ...tc, status: "error" as UaiToolCallStatus, result: "Aborted" } : tc,
                    ),
                };
            }
            return msg;
        });

        const toolMessages: UaiChatMessage[] = unresolved.map((tc) => ({
            id: crypto.randomUUID(),
            role: "tool",
            content: "Aborted",
            toolCallId: tc.id,
            timestamp: new Date(),
        }));

        this.#messages.next([...updated, ...toolMessages]);
    }

    async regenerateLastMessage(): Promise<void> {
        if (!this.#client) return;

        // Never regenerate mid-run, nor while an interrupt is still open: the outstanding approval or
        // tool call lives in the very tail we are about to drop, so the resume would have nothing left to
        // correlate against.
        if (this.#agentState.value !== undefined) return;

        const messages = this.#messages.value;

        // Cut back to the user message being answered again, not merely the last assistant message. A
        // tool-using turn leaves tool-call and tool-result entries in between, and a persisted strategy
        // drops the whole trailing block server-side, so anything less leaves the two views out of step.
        let lastUserIndex = -1;
        for (let i = messages.length - 1; i >= 0; i--) {
            if (messages[i].role === "user") {
                lastUserIndex = i;
                break;
            }
        }

        // Nothing to answer, or nothing after it to replace.
        if (lastUserIndex === -1 || lastUserIndex === messages.length - 1) return;

        const truncatedMessages = messages.slice(0, lastUserIndex + 1);

        // A message a guardrail blocked never reached the agent or the store, so regenerating it asks it
        // again: there is no stored answer to truncate, and it is sent as new (#712).
        const lastUserMessageId = messages[lastUserIndex].id;
        const reasking = this.#localOnlyMessageIds.has(lastUserMessageId);

        this.#agentState.next({ status: "thinking" });
        const signal = this.#startTurn();

        // Reconcile the durable store BEFORE touching the display: if the truncate fails the thread is
        // left exactly as it was, rather than losing the old answer with no replacement coming.
        if (!reasking) {
            try {
                await this.#strategy.onTruncate?.(truncatedMessages);
            } catch (error) {
                console.error("Regenerate aborted: the stored conversation could not be truncated.", error);
                this.#agentState.next(undefined);
                return;
            }
        }

        this.#runStartMessageId = reasking ? lastUserMessageId : null;

        this.#messages.next(truncatedMessages);

        this.#streamingContent.next("");
        this.#currentToolCalls = [];
        this.#currentAssistantMessageId = null;
        this.#errorHandled = false;

        if (signal.aborted) return;
        if (this.#collectContext && !(await this.#refreshPendingContext())) return;

        if (reasking) {
            this.#localOnlyMessageIds.delete(lastUserMessageId);
        }

        const frontendTools = this.#frontendToolManager?.frontendTools ?? [];
        this.#client.sendMessage(
            this.#outbound(truncatedMessages),
            frontendTools,
            this.#pendingContext,
            undefined,
            this.#previousAgentIdForRequest(),
            signal,
        );
    }

    /**
     * Loads the conversation's initial messages via the strategy (server-persisted surfaces fetch
     * from the durable store; client-owned returns none) and seeds the display. Display-only — the
     * server supplies the authoritative history to the model on each turn.
     */
    async loadInitialMessages(): Promise<void> {
        this.#messages.next(this.#sanitizeOrphanedToolCalls(await this.#strategy.loadInitial()));
    }

    /**
     * Repairs a restored thread where an assistant `toolCalls` entry has no matching tool-role
     * result message -- e.g. the turn was saved between the tool-call interrupt and the tool
     * actually resolving (#381). Inserts a synthesized "result unavailable" tool message right
     * after the assistant message so the history sent to the provider on the next turn never has
     * a tool_use with nothing after it.
     */
    #sanitizeOrphanedToolCalls(messages: UaiChatMessage[]): UaiChatMessage[] {
        const resultIds = new Set(messages.filter((m) => m.role === "tool").map((m) => m.toolCallId));
        let changed = false;
        const repaired: UaiChatMessage[] = [];

        for (const msg of messages) {
            repaired.push(msg);
            if (msg.role !== "assistant" || !msg.toolCalls?.length) continue;

            for (const tc of msg.toolCalls) {
                if (!resultIds.has(tc.id)) {
                    changed = true;
                    repaired.push({
                        id: crypto.randomUUID(),
                        role: "tool",
                        content: "Result unavailable (conversation was restored).",
                        toolCallId: tc.id,
                        timestamp: msg.timestamp,
                    });
                }
            }
        }

        return changed ? repaired : messages;
    }

    #createClient(): void {
        if (!this.#agent) return;

        this.#client = this.#strategy.createClient(
            this.#agent,
            {
                onTextStart: (messageId) => {
                    // The model is generating again -- if the caption still says "Calling
                    // <tool>..." from the last tool call, fall back to "Thinking...". Only
                    // replace an "executing" caption so an awaiting_input state isn't clobbered.
                    if (this.#agentState.value?.status === "executing") {
                        this.#agentState.next({ status: "thinking" });
                    }

                    const messages = this.#messages.value;
                    const lastMessage = messages[messages.length - 1];

                    const isAfterTool =
                        lastMessage?.role === "tool" ||
                        (lastMessage?.role === "assistant" && lastMessage.toolCalls?.length);

                    const isDifferentMessageId =
                        messageId && this.#currentAssistantMessageId && messageId !== this.#currentAssistantMessageId;

                    if (isAfterTool || isDifferentMessageId) {
                        const newMessage: UaiChatMessage = {
                            id: messageId || crypto.randomUUID(),
                            role: "assistant",
                            content: "",
                            timestamp: new Date(),
                            agentName: this.#resolvedAgent.value?.agentName,
                        };
                        this.#messages.next([...messages, newMessage]);
                        this.#currentAssistantMessageId = newMessage.id;
                    } else if (!this.#currentAssistantMessageId) {
                        const newMessage: UaiChatMessage = {
                            id: messageId || crypto.randomUUID(),
                            role: "assistant",
                            content: "",
                            timestamp: new Date(),
                            agentName: this.#resolvedAgent.value?.agentName,
                        };
                        this.#messages.next([...messages, newMessage]);
                        this.#currentAssistantMessageId = newMessage.id;
                    }
                },
                onTextDelta: (delta) => {
                    this.#streamingContent.next(this.#streamingContent.value + delta);

                    if (this.#currentAssistantMessageId) {
                        const messages = this.#messages.value.map((msg) =>
                            msg.id === this.#currentAssistantMessageId ? { ...msg, content: msg.content + delta } : msg,
                        );
                        this.#messages.next(messages);
                    }
                },
                onTextEnd: () => {
                    // Text complete
                },
                onToolCallStart: (info) => {
                    let messages = [...this.#messages.value];

                    // A backend HITL approval call is emitted once on the initial run (shown
                    // pending while awaiting approval) and AGAIN on the resume run once it
                    // actually executes. Correlate by tool call id so the existing entry
                    // transitions in place — matching the single-entry frontend-tool behaviour —
                    // rather than appending a duplicate card.
                    const existingIndex = messages.findIndex(
                        (m) => m.role === "assistant" && m.toolCalls?.some((tc) => tc.id === info.id),
                    );

                    if (existingIndex !== -1) {
                        const existing = messages[existingIndex];
                        // A denied approval call is already marked "error"; don't revive it to
                        // "executing" if the resume stream happens to re-surface the call.
                        const nextStatus = (tc: UaiToolCallInfo): UaiToolCallStatus =>
                            tc.status === "error" ? "error" : "executing";
                        messages[existingIndex] = {
                            ...existing,
                            toolCalls: existing.toolCalls!.map((tc) =>
                                tc.id === info.id ? { ...tc, status: nextStatus(tc) } : tc,
                            ),
                        };
                        this.#currentAssistantMessageId = existing.id;
                        const existingCall = existing.toolCalls!.find((tc) => tc.id === info.id);
                        this.#currentToolCalls = [
                            ...this.#currentToolCalls.filter((tc) => tc.id !== info.id),
                            { ...info, status: existingCall ? nextStatus(existingCall) : "executing" },
                        ];
                        this.#messages.next(messages);
                        this.#agentState.next({ status: "executing", currentStep: `Calling ${info.name}...` });
                        return;
                    }

                    const toolCall: UaiToolCallInfo = { ...info, status: "pending" };
                    this.#currentToolCalls = [...this.#currentToolCalls, toolCall];

                    if (!this.#currentAssistantMessageId) {
                        const newMessage: UaiChatMessage = {
                            id: crypto.randomUUID(),
                            role: "assistant",
                            content: "",
                            toolCalls: [toolCall],
                            timestamp: new Date(),
                            agentName: this.#resolvedAgent.value?.agentName,
                        };
                        messages.push(newMessage);
                        this.#currentAssistantMessageId = newMessage.id;
                    } else {
                        messages = messages.map((msg) =>
                            msg.id === this.#currentAssistantMessageId
                                ? { ...msg, toolCalls: [...(msg.toolCalls || []), toolCall] }
                                : msg,
                        );
                    }

                    this.#messages.next(messages);
                    this.#agentState.next({ status: "executing", currentStep: `Calling ${info.name}...` });
                },
                onToolCallArgsEnd: (id, args) => this.#handleToolCallArgsEnd(id, args),
                onToolCallResult: (id, result) => this.#handleServerToolResult(id, result),
                onRunFinished: (event) => this.#handleRunFinished(event),
                onStateSnapshot: (state) => this.#agentState.next(state),
                onStateDelta: (delta) => {
                    const merged = { ...this.#agentState.value, ...delta } as UaiAgentState;
                    this.#agentState.next(merged);
                },
                onMessagesSnapshot: (snapshot) => this.#mergeMessagesSnapshot(snapshot),
                onCustomEvent: (name, value) => {
                    if (name === "agent_selected") {
                        const agentInfo = value as {
                            agentId: string;
                            agentName: string;
                            agentAlias: string;
                            selectorId?: string;
                            reason?: string | null;
                        };
                        this.#resolvedAgent.next(agentInfo);
                    } else if (name === "conversation_persisted_boundary") {
                        // Authoritative correction for a persisted strategy's own "already sent"
                        // boundary — see the onServerPersistedBoundary contract (umbraco/Umbraco.AI#375).
                        const { lastPersistedMessageId } = value as { lastPersistedMessageId: string };
                        this.#strategy.onServerPersistedBoundary?.(lastPersistedMessageId, this.#messages.value);
                    }
                },
                onError: (error, code) => {
                    console.error("Run error:", error);
                    this.#errorHandled = true;
                    const blocked = code === "GuardrailBlocked";
                    if (blocked) {
                        this.#dropBlockedTurn();
                    }
                    this.#handleError(error.message, blocked);
                },
            },
        );
    }

    #handleToolCallArgsEnd(toolCallId: string, argsJson: string): void {
        const parsedArgs = safeParseJson(argsJson);

        this.#currentToolCalls = this.#currentToolCalls.map((tc) =>
            tc.id === toolCallId ? { ...tc, arguments: argsJson, parsedArgs } : tc,
        );

        const messages = this.#messages.value.map((msg) => {
            if (msg.id === this.#currentAssistantMessageId && msg.toolCalls) {
                return {
                    ...msg,
                    toolCalls: msg.toolCalls.map((tc) =>
                        tc.id === toolCallId ? { ...tc, arguments: argsJson, parsedArgs } : tc,
                    ),
                };
            }
            return msg;
        });
        this.#messages.next(messages);
    }

    /**
     * Sets the status (and optional result) of a tool call by id, wherever it lives in the
     * conversation. Used to mark a denied backend-approval call as errored at decision time.
     */
    #setToolCallStatus(toolCallId: string, status: UaiToolCallStatus, result?: string): void {
        const patch = (tc: UaiToolCallInfo): UaiToolCallInfo =>
            tc.id === toolCallId ? { ...tc, status, ...(result !== undefined ? { result } : {}) } : tc;

        this.#currentToolCalls = this.#currentToolCalls.map(patch);
        this.#messages.next(
            this.#messages.value.map((msg) =>
                msg.role === "assistant" && msg.toolCalls?.some((tc) => tc.id === toolCallId)
                    ? { ...msg, toolCalls: msg.toolCalls.map(patch) }
                    : msg,
            ),
        );
    }

    #handleServerToolResult(toolCallId: string, result: string): void {
        // Preserve a denied approval call's "error" status — don't let the resume stream's
        // result flip it to a completed tick.
        const nextStatus = (tc: UaiToolCallInfo): UaiToolCallStatus =>
            tc.status === "error" ? "error" : "completed";

        this.#currentToolCalls = this.#currentToolCalls.map((tc) =>
            tc.id === toolCallId ? { ...tc, status: nextStatus(tc), result } : tc,
        );

        const updated = this.#messages.value.map((msg) => {
            if (msg.id === this.#currentAssistantMessageId && msg.toolCalls) {
                return {
                    ...msg,
                    toolCalls: msg.toolCalls.map((tc) =>
                        tc.id === toolCallId ? { ...tc, status: nextStatus(tc), result } : tc,
                    ),
                };
            }
            return msg;
        });

        const toolMessage: UaiChatMessage = {
            id: crypto.randomUUID(),
            role: "tool",
            content: result,
            toolCallId: toolCallId,
            timestamp: new Date(),
        };

        this.#messages.next([...updated, toolMessage]);

        // If no other tool call is still pending/executing, the caption shouldn't keep
        // naming this tool while the model generates its next turn.
        const stillRunning = this.#currentToolCalls.some(
            (tc) => tc.status === "pending" || tc.status === "executing",
        );
        if (!stillRunning && this.#agentState.value?.status === "executing") {
            this.#agentState.next({ status: "thinking" });
        }
    }

    /**
     * The approvals a run paused with, when it asked for several at once (parallel tool calls). They are
     * shown one card at a time and answered together in a single resume: a resume that leaves one out has
     * the server deny it. Replaced or cleared when a new turn starts, so a stale card's answer is dropped.
     */
    #approvalBatch?: object;

    #handleRunFinished(event: {
        outcome: string;
        interrupt?: UaiInterruptInfo;
        interrupts?: UaiInterruptInfo[];
        error?: string;
    }): void {
        this.#streamingContent.next("");

        const assistantMessageId = this.#currentAssistantMessageId;

        this.#currentAssistantMessageId = null;
        this.#currentToolCalls = [];

        if (event.outcome === "error") {
            if (!this.#errorHandled) {
                this.#handleError(event.error);
            }
            return;
        }

        if (event.outcome === "interrupt" && event.interrupt) {
            // Several approvals are asked together only when every interrupt is one; any other mix keeps
            // the single-interrupt flow, which handles the first.
            const approvals = event.interrupts?.length ? event.interrupts : [event.interrupt];
            const handled =
                approvals.length > 1 && approvals.every((i) => i.reason === "human_approval")
                    ? this.#handleApprovalBatch(assistantMessageId, approvals)
                    : this.#handlerRegistry.handle(
                          event.interrupt,
                          this.#createInterruptContext(assistantMessageId, event.interrupt),
                      );
            if (handled) {
                // A "tool_call" interrupt only pauses here until UaiToolExecutionHandler runs the
                // frontend tool and resumes -- persisting now would capture the assistant's tool_use
                // with no matching tool_result yet, and a provider such as Anthropic rejects that
                // shape on the very next turn (#381). The resumed run's own RUN_FINISHED calls
                // onTurnComplete once the result is actually in.
                //
                // Every other interrupt reason (HITL approval, custom) advances the persisted
                // boundary here even though the run ends for the display: whatever the server holds
                // at this point is durably stored (an interrupt is a real HTTP response, not a
                // dropped connection), and HTTP turns are serial, so it's current before the resume's
                // next send. Skipping this stalled `#persisted` on every HITL/tool-approval turn, so
                // the *next* turn re-sent (and the server re-persisted) the same prefix — the bug that
                // made the duplication compound turn over turn. No-op for the client-owned default
                // strategy either way.
                if (event.interrupt.reason !== "tool_call") {
                    this.#strategy.onTurnComplete?.(this.#messages.value);
                }
                return;
            }
        }

        // Turn finished without an outstanding interrupt: the server-persisted strategy (if any) can
        // now treat everything up to here as durably stored (HTTP turns are serial, so the store is
        // current before the next send). No-op for the client-owned default.
        this.#strategy.onTurnComplete?.(this.#messages.value);

        this.#agentState.next(undefined);
    }

    /** Shows each approval's card in turn, then resumes once with every answer. */
    #handleApprovalBatch(assistantMessageId: string | null, interrupts: UaiInterruptInfo[]): boolean {
        const batch = {};
        this.#approvalBatch = batch;
        const answers: Array<{ interrupt: UaiInterruptInfo; response?: unknown }> = [];

        const show = (index: number): boolean => {
            const interrupt = interrupts[index];
            const context = this.#createInterruptContext(assistantMessageId, interrupt);
            return this.#handlerRegistry.handle(interrupt, {
                ...context,
                resume: (response?: unknown) => {
                    // Cancelled, or a new turn started: drop the answers collected so far.
                    if (context.signal?.aborted || this.#approvalBatch !== batch) return;
                    answers.push({ interrupt, response });
                    if (index + 1 < interrupts.length) {
                        show(index + 1);
                        return;
                    }
                    this.#approvalBatch = undefined;
                    this.#runStartMessageId = null;
                    void this.#resumeApprovals(answers);
                },
            });
        };
        return show(0);
    }

    #createInterruptContext(assistantMessageId: string | null, interrupt?: UaiInterruptInfo): UaiInterruptContext {
        // A frontend tool or approval can finish after the user cancelled the turn; resuming then would
        // start the cancelled run again (#692).
        const signal = this.#turnAbort?.signal;
        return {
            resume: (response?: unknown) => {
                if (signal?.aborted) return;
                void this.#resumeRun(response, interrupt);
            },
            signal,
            setAgentState: (state?: UaiAgentState) => this.#agentState.next(state),
            lastAssistantMessageId: assistantMessageId ?? this.#currentAssistantMessageId ?? undefined,
            messages: this.#messages.value,
        };
    }

    #handleError(error?: string, localOnly = false): void {
        const errorMessage: UaiChatMessage = {
            id: crypto.randomUUID(),
            role: "assistant",
            content: `Error: ${error ?? "An error occurred"}`,
            timestamp: new Date(),
        };
        if (localOnly) {
            this.#localOnlyMessageIds.add(errorMessage.id);
        }
        this.#messages.next([...this.#messages.value, errorMessage]);
        this.#agentState.next(undefined);
    }

    /**
     * A model-based guardrail can only check a response once it has finished streaming, so the blocked
     * text is already on screen when the block arrives. Remove it, leaving just the block notice, so it
     * is neither shown nor sent back to the agent and stored on the next turn (#712).
     *
     * The rest of the blocked turn stays on screen but is kept local too: the question and any tool calls
     * the run made. Nothing of a blocked run is stored, and the agent sent the question again would answer
     * it again, and be blocked again, instead of answering what was asked next.
     */
    #dropBlockedTurn(): void {
        const messages = this.#messages.value;
        const start = this.#runStartMessageId ? messages.findIndex((m) => m.id === this.#runStartMessageId) : -1;
        if (start >= 0) {
            messages.slice(start).forEach((m) => this.#localOnlyMessageIds.add(m.id));
        }
        this.#runStartMessageId = null;

        const blockedMessageId = this.#currentAssistantMessageId;
        this.#streamingContent.next("");
        this.#currentAssistantMessageId = null;
        if (!blockedMessageId) return;

        this.#messages.next(
            this.#messages.value.flatMap((msg) => {
                if (msg.id !== blockedMessageId) return [msg];
                // Only the text was checked. Tool calls the run already made stay, with their results.
                return msg.toolCalls?.length ? [{ ...msg, content: "" }] : [];
            }),
        );
    }

    /** What the strategy would send, minus anything only meant for the chat display. */
    #outbound(messages: UaiChatMessage[]): UaiChatMessage[] {
        return this.#strategy.outbound(messages).filter((msg) => !this.#localOnlyMessageIds.has(msg.id));
    }

    async #resumeRun(response?: unknown, interrupt?: UaiInterruptInfo): Promise<void> {
        // The run that paused for this interrupt was stored, so a block from here on only drops the
        // blocked text, not the question.
        this.#runStartMessageId = null;
        // Backend human_approval interrupts resume via an AG-UI resume entry — NOT a chat
        // message. The decision payload ({ approved: bool }) is correlated server-side by
        // the interrupt id ("approval:<callId>"); the pending tool call is already replayed
        // in the assistant message history, so we must not inject the raw decision as a
        // user turn (it would pollute the conversation and skip the resume path entirely).
        if (interrupt?.reason === "human_approval") {
            await this.#resumeApprovals([{ interrupt, response }]);
            return;
        }

        // Frontend tool_call / generic resume: the tool result is already appended to the
        // message history (#handleToolResult), so re-sending the messages resumes the run.
        // A non-undefined response is surfaced as a user turn (legacy input-interrupt path).
        this.#agentState.next({ status: "thinking" });
        if (this.#collectContext && !(await this.#refreshPendingContext())) return;

        if (response !== undefined) {
            const userMessage: UaiChatMessage = {
                id: crypto.randomUUID(),
                role: "user",
                content: typeof response === "string" ? response : JSON.stringify(response),
                timestamp: new Date(),
            };
            this.#messages.next([...this.#messages.value, userMessage]);
        }
        const frontendTools = this.#frontendToolManager?.frontendTools ?? [];
        this.#client?.sendMessage(
            this.#outbound(this.#messages.value),
            frontendTools,
            this.#pendingContext,
            undefined,
            this.#previousAgentIdForRequest(),
            this.#turnAbort?.signal,
        );
    }

    /** Resumes the run with one AG-UI resume entry per approval answered (one for a single approval). */
    async #resumeApprovals(answers: Array<{ interrupt: UaiInterruptInfo; response?: unknown }>): Promise<void> {
        const resume = answers.map(({ interrupt, response }) => {
            const payload = typeof response === "string" ? safeParseJson(response) : response;
            const approved = (payload as { approved?: boolean } | null)?.approved === true;

            // On denial, mark the pending approval tool-call entry as errored (red) so it matches
            // the frontend-tool deny UX (#handleToolResult maps a denied result to "error", not a
            // completed tick). The run still resumes so the model is told it was denied and can
            // respond; the guards in onToolCallStart / #handleServerToolResult keep the resume
            // stream from flipping this back to executing/completed.
            if (!approved) {
                const toolCallId =
                    (interrupt.payload?.toolCallId as string | undefined) ??
                    (interrupt.id.startsWith("approval:") ? interrupt.id.slice("approval:".length) : undefined);
                if (toolCallId) {
                    this.#setToolCallStatus(toolCallId, "error", "Approval denied");
                }
            }
            return { interruptId: interrupt.id, status: "resolved" as const, payload };
        });

        this.#agentState.next({ status: "thinking" });
        if (this.#collectContext && !(await this.#refreshPendingContext())) return;

        const frontendTools = this.#frontendToolManager?.frontendTools ?? [];
        this.#client?.sendMessage(
            this.#outbound(this.#messages.value),
            frontendTools,
            this.#pendingContext,
            resume,
            this.#previousAgentIdForRequest(),
            this.#turnAbort?.signal,
        );
    }

    #handleToolResult(result: UaiFrontendToolResult): void {
        const resultContent = typeof result.result === "string" ? result.result : JSON.stringify(result.result);
        const newStatus: UaiToolCallStatus = result.error ? "error" : "completed";

        const updated = this.#messages.value.map((msg) => {
            if (msg.role === "assistant" && msg.toolCalls) {
                return {
                    ...msg,
                    toolCalls: msg.toolCalls.map((tc) =>
                        tc.id === result.toolCallId ? { ...tc, status: newStatus, result: resultContent } : tc,
                    ),
                };
            }
            return msg;
        });

        const toolMessage: UaiChatMessage = {
            id: crypto.randomUUID(),
            role: "tool",
            content: resultContent,
            toolCallId: result.toolCallId,
            timestamp: new Date(),
        };
        this.#messages.next([...updated, toolMessage]);
    }

    #handleToolStatusUpdate(update: UaiFrontendToolStatusUpdate): void {
        const updated = this.#messages.value.map((msg) => {
            if (msg.role === "assistant" && msg.toolCalls) {
                return {
                    ...msg,
                    toolCalls: msg.toolCalls.map((tc) =>
                        tc.id === update.toolCallId ? { ...tc, status: update.status } : tc,
                    ),
                };
            }
            return msg;
        });
        this.#messages.next(updated);
    }

    /**
     * Merge a server messages snapshot with existing client messages.
     * Preserves client-only properties (agentName, contentParts, timestamp)
     * for messages that already exist, while adopting updates from the snapshot
     * (e.g., file ID references replacing base64 data).
     */
    #mergeMessagesSnapshot(snapshot: UaiChatMessage[]): void {
        const existing = this.#messages.value;

        // Build lookup of existing messages by ID for O(1) matching
        const existingById = new Map<string, UaiChatMessage>();
        for (const msg of existing) {
            existingById.set(msg.id, msg);
        }

        // Merge: use snapshot order/content, but preserve client-enriched properties
        const merged = snapshot.map((snapshotMsg) => {
            const clientMsg = existingById.get(snapshotMsg.id);
            if (!clientMsg) {
                return snapshotMsg;
            }

            return {
                ...snapshotMsg,
                // Preserve client-only properties
                agentName: clientMsg.agentName ?? snapshotMsg.agentName,
                timestamp: clientMsg.timestamp,
                // Use client contentParts if snapshot doesn't have them
                // (snapshot may have updated file references)
                contentParts: snapshotMsg.contentParts ?? clientMsg.contentParts,
            };
        });

        // The snapshot is built from what was sent, which leaves out local-only messages. Keep each one
        // after the message it followed, so a blocked turn doesn't vanish from the chat.
        existing.forEach((msg, i) => {
            if (!this.#localOnlyMessageIds.has(msg.id) || merged.some((m) => m.id === msg.id)) return;
            const at = i === 0 ? 0 : merged.findIndex((m) => m.id === existing[i - 1].id) + 1;
            if (i === 0 || at > 0) merged.splice(at, 0, msg);
        });

        this.#messages.next(merged);
    }
}
