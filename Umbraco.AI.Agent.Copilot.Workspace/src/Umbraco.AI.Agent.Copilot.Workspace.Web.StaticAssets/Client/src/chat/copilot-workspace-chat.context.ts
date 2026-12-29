import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbArrayState, UmbBasicState, UmbBooleanState } from "@umbraco-cms/backoffice/observable-api";
import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import {
    UaiRunController,
    UaiToolRendererManager,
    UaiFrontendToolManager,
    UaiHitlContext,
    UAI_HITL_CONTEXT,
    UAI_CHAT_CONTEXT,
    UaiHitlInterruptHandler,
    UaiDefaultInterruptHandler,
    UaiStarterPromptsController,
    type UaiApprovalAnswer,
    type UaiChatContextApi,
    type UaiChatMessage,
    type UaiObservedReply,
    type UaiQueuedDraft,
    type UaiQueuedMessage,
    type UaiStarterPromptEntry,
    type UaiInputContent,
} from "@umbraco-ai/agent-ui";
import { BehaviorSubject, Subject, type Observable, type Subscription } from "@umbraco-cms/backoffice/external/rxjs";
import {
    UAI_COPILOT_WORKSPACE_HUB_CONTEXT,
    type UaiCopilotWorkspaceHubContext,
} from "../hub/copilot-workspace-hub.context.js";
import { UaiCollaborativeWatch } from "../hub/collaborative-watch.controller.js";
import type { UaiQueueItem } from "../hub/collaborative-queue.controller.js";
import { uaiHandleRunRefused } from "../hub/run-refused.js";
import { UaiConversationRepository } from "../conversation/repository/conversation.repository.js";
import type { UaiConversationDetailModel } from "../conversation/types.js";
import {
    UAI_CONVERSATION_WORKSPACE_CONTEXT,
    type UaiConversationTarget,
    type UaiConversationWorkspaceContext,
} from "../conversation/workspace/conversation-workspace.context.js";
import { UaiServerPersistedConversationStrategy } from "./server-persisted-conversation.strategy.js";
import { UaiWorkspaceAgentRepository, type UaiWorkspaceAgentItem } from "./workspace-agent.repository.js";
import {
    stashPendingFirstMessage,
    takePendingFirstMessage,
    type UaiPendingFirstMessage,
} from "./pending-first-message.js";
import { uaiIsLeaving } from "../share/leave/leaving.js";
import {
    copilotWorkspaceConversationPath,
    navigateToWorkspacePath,
    UAI_COPILOT_WORKSPACE_SECTION_PATH,
} from "../paths.js";

/** The "Auto" agent option — persisted as agentIdOrAlias "auto"; the backend then auto-selects. */
const AUTO_AGENT: UaiWorkspaceAgentItem = { id: "auto", name: "Auto", alias: "auto" };

/** Max length of an auto-derived conversation title before it's truncated with an ellipsis. */
const AUTO_TITLE_MAX_LENGTH = 60;

/** Derives a conversation title from the first user message (collapsed whitespace, truncated). */
function deriveConversationTitle(content: string): string {
    const text = content.trim().replace(/\s+/g, " ");
    if (!text) return "";
    return text.length > AUTO_TITLE_MAX_LENGTH ? `${text.slice(0, AUTO_TITLE_MAX_LENGTH).trimEnd()}…` : text;
}

/** A stable key for a workspace target, to skip re-initialising the run controller for the same one. */
function targetKey(target: UaiConversationTarget): string {
    return target.isDraft ? "draft" : (target.id ?? "none");
}

/**
 * Chat runtime for the Copilot Workspace. Implements `UaiChatContextApi` so the shared `<uai-chat>`
 * subtree drives off it, wrapping a `UaiRunController` on the server-persisted conversation strategy
 * (durable history; the client sends only the new turn).
 *
 * It is NOT the source of truth for *which* conversation is open — that is the workspace store
 * ({@link UaiConversationWorkspaceContext}), which it consumes: it re-keys its thread reactively off the
 * store's {@link UaiConversationWorkspaceContext.target$} and resolves the agent picker off
 * `conversation$`. It owns only the chat mechanics: the run controller, the agent picker, sending, and
 * draft→create-on-first-message promotion.
 */
export class UaiCopilotWorkspaceChatContext extends UmbControllerBase implements UaiChatContextApi {
    public readonly IS_COPILOT_WORKSPACE_CONTEXT = true;

    #conversationRepository: UaiConversationRepository;
    #agentRepository: UaiWorkspaceAgentRepository;
    #strategy: UaiServerPersistedConversationStrategy;
    #runController: UaiRunController;
    #hitlContext: UaiHitlContext;
    #toolRendererManager: UaiToolRendererManager;

    #store?: UaiConversationWorkspaceContext;

    #agents = new UmbArrayState<UaiWorkspaceAgentItem>([], (x) => x.id);
    #selectedAgent = new UmbBasicState<UaiWorkspaceAgentItem | undefined>(undefined);
    #starterPrompts: UaiStarterPromptsController;
    #agentsLoading = new UmbBooleanState(false);
    /** True once `loadInitialMessages()` has resolved for the *currently targeted* conversation — reset to
     *  false the moment the target changes. Consumed by the view to gate the composer alongside the store's
     *  `isResolved$`, so a user can't send before the server-persisted strategy's `#persisted` boundary is
     *  correct (sending too early re-uploads already-stored messages as "new", duplicating them). */
    #historyLoaded = new UmbBooleanState(false);

    /** Local mirror of the store's conversation (draft or persisted), for agent resolution + auto-titling. */
    #conversation?: UaiConversationDetailModel;
    /** The target the run controller is currently keyed to (guards duplicate re-inits). */
    #currentTargetKey?: string;
    /**
     * Memoised `loadAgents()` call, so `#syncTarget` can await the *same* in-flight load the view kicked
     * off rather than firing a second request. `loadAgents()` itself never rejects (the repository logs
     * and returns on failure), so awaiting this can't throw.
     */
    #agentsReady?: Promise<void>;
    /** Guards against a second send racing the create request during draft promotion. */
    #creating = false;
    #userKey?: string;
    /** The last message sent with the user's waiting approval requests on screen. */
    #sentSeeing?: { messageId: string; seenRequests: string[] };
    #agentReadonly = new UmbBooleanState(false);
    readonly agentReadonly$ = this.#agentReadonly.asObservable();
    /** A draft's first message, until the chat has loaded and it can be sent. */
    #firstMessage?: { id: string; message: UaiPendingFirstMessage };
    #hub?: UaiCopilotWorkspaceHubContext;
    #watch?: UaiCollaborativeWatch;
    #project?: { id?: string; hasActiveShares?: boolean };
    /** The persisted conversation the run controller is keyed to, and its first load. */
    #openId?: string;
    #initialLoad: Promise<unknown> = Promise.resolve();
    #startLoad?: () => void;
    #hubSubscriptions: Subscription[] = [];
    #queueSubscription?: Subscription;
    #watcherRemoval?: () => void;
    #unregisterQueue?: () => void;
    /** The conversation whose queue the two calls above belong to. */
    #liveId?: string;

    /** Someone else's reply is being shown. */
    #replyObserved = false;
    #typingNames = new BehaviorSubject<string[]>([]);
    readonly typingNames$ = this.#typingNames.asObservable();
    #queued = new BehaviorSubject<UaiQueuedMessage[] | undefined>(undefined);
    readonly queue$ = this.#queued.asObservable();
    #returnedDraft = new Subject<UaiQueuedDraft>();
    /** A first message whose chat couldn't be created, for the composer to take back. */
    readonly returnedDraft$ = this.#returnedDraft.asObservable();

    /** Set once this context is torn down, so an in-flight promotion doesn't navigate after the user left. */
    #destroyed = false;

    readonly agents = this.#agents.asObservable();
    readonly selectedAgent = this.#selectedAgent.asObservable();
    readonly agentsLoading = this.#agentsLoading.asObservable();
    readonly historyLoaded$ = this.#historyLoaded.asObservable();

    get observedReply$(): Observable<UaiObservedReply | undefined> {
        return this.#runController.observedReply$;
    }
    get messages$() {
        return this.#runController.messages$;
    }
    get streamingContent$() {
        return this.#runController.streamingContent$;
    }
    get agentState$() {
        return this.#runController.agentState$;
    }
    get isRunning$() {
        return this.#runController.isRunning$;
    }
    get resolvedAgent$() {
        return this.#runController.resolvedAgent$;
    }
    get starterPrompts$() {
        return this.#starterPrompts.starterPrompts$;
    }
    sendStarterPrompt(entry: UaiStarterPromptEntry, contentParts?: UaiInputContent[]): void {
        this.#starterPrompts.sendStarterPrompt(entry, contentParts);
    }
    get toolRendererManager(): UaiToolRendererManager {
        return this.#toolRendererManager;
    }
    get hitlInterrupt$() {
        return this.#hitlContext.interrupt$;
    }
    get pendingApproval$() {
        return this.#hitlContext.pendingApproval$;
    }

    constructor(host: UmbControllerHost) {
        super(host);

        this.#conversationRepository = new UaiConversationRepository(host);
        this.#agentRepository = new UaiWorkspaceAgentRepository(host);
        this.#hitlContext = new UaiHitlContext(host);
        this.#toolRendererManager = new UaiToolRendererManager(host);
        this.#strategy = new UaiServerPersistedConversationStrategy(
            this.#conversationRepository,
            () => new Map(this.#agents.getValue().map((agent) => [agent.id, agent.name])),
            {
                getCurrentUserKey: () => this.#userKey,
                onRequest: () => {
                    this.#watch?.ownRunStarted();
                    if (this.#liveId) this.#hub?.queue.ownRunStarted(this.#liveId);
                },
            },
        );
        const frontendToolManager = new UaiFrontendToolManager(host);

        this.#runController = new UaiRunController(host, this.#hitlContext, {
            toolRendererManager: this.#toolRendererManager,
            frontendToolManager,
            conversationStrategy: this.#strategy,
            interruptHandlers: [new UaiHitlInterruptHandler(this), new UaiDefaultInterruptHandler()],
            onRunRefused: (error, message) => this.#handleRunRefused(error, message),
        });
        // A queued message may have been waiting for the card to clear.
        this.observe(this.#hitlContext.interrupt$, (card) => {
            if (!card) this.#onIdle();
        });
        this.observe(this.#runController.isRunning$, (running) => {
            if (!running) this.#onIdle();
        });
        this.observe(this.#runController.observedReply$, (reply) => (this.#replyObserved = !!reply));

        this.#starterPrompts = new UaiStarterPromptsController(host, {
            selectedAgent$: this.selectedAgent,
            // The repository's own list, filtered to agents on the copilot-workspace surface, but never
            // carrying the synthetic AUTO_AGENT option -- so it doubles as both the "is a real agent
            // selected" check and the Auto-mode merge source. No new availability logic.
            availableAgents$: this.#agentRepository.agentItems$,
            selectAgent: (agentId) => this.selectAgent(agentId),
            sendUserMessage: (content, contentParts) => this.sendUserMessage(content, contentParts),
        });

        // Maintain the picker's agent list (with an "Auto" option when >1 agent), keeping the current
        // selection valid as the catalog loads/changes. Agents load asynchronously and often arrive AFTER
        // a conversation opens (empty list, no selection), so default-select whenever there's no valid
        // current pick — otherwise the picker stays empty even though agents exist.
        this.observe(this.#agentRepository.agentItems$, (agents) => {
            const displayAgents = agents.length > 1 ? [AUTO_AGENT, ...agents] : [...agents];
            this.#agents.setValue(displayAgents);

            const selected = this.#selectedAgent.getValue();
            const stillValid = selected && displayAgents.some((a) => a.id === selected.id);
            if (!stillValid && displayAgents.length > 0) {
                this.#selectedAgent.setValue(this.#resolveSelectedAgent(displayAgents));
            }
        });

        this.provideContext(UAI_CHAT_CONTEXT, this);
        this.provideContext(UAI_HITL_CONTEXT, this.#hitlContext);

        // Not taken from the hub: a Viewer's chat needs it and never uses the hub.
        this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
            this.observe(context?.unique, (unique) => (this.#userKey = unique), "uaiCurrentUser");
        });

        // React to the store: re-key the thread when the open target changes, and resync the agent
        // picker when the loaded conversation (its stored agent choice) arrives/changes.
        this.consumeContext(UAI_CONVERSATION_WORKSPACE_CONTEXT, (store) => {
            this.#store = store;
            this.observe(store?.target$, (target) => target && void this.#syncTarget(target));
            this.observe(store?.conversation$, (conversation) => {
                this.#conversation = conversation;
                this.#agentReadonly.setValue(conversation?.access === "Collaborator");
                this.#selectedAgent.setValue(this.#resolveSelectedAgent(this.#agents.getValue()));
                this.#syncLive();
            });
            this.observe(store?.project$, (project) => {
                this.#project = project;
                this.#syncLive();
            });
        });
        this.consumeContext(UAI_COPILOT_WORKSPACE_HUB_CONTEXT, (hub) => {
            if (hub) this.#attachHub(hub);
        });
    }

    #attachHub(hub: UaiCopilotWorkspaceHubContext): void {
        if (hub === this.#hub) return;
        this.#hub = hub;
        this.#watch = new UaiCollaborativeWatch(
            hub.connection,
            hub.queue,
            this.#watchedChat(),
            () => hub.currentUserKey,
        );
        this.#hubSubscriptions.push(
            this.#watch.typingNames$.subscribe((names) => this.#typingNames.next(names)),
            hub.connection.connected$.subscribe(() => this.#emitQueue()),
        );
        this.#syncLive();
    }

    #watchedChat() {
        const chat = this;
        return {
            get isRunning() {
                return chat.#runController.isRunning;
            },
            get isShared() {
                return chat.#isShared();
            },
            get isLoaded() {
                return chat.#historyLoaded.getValue();
            },
            reload: () => this.#reloadThread(),
            observeRun: (userName: string) =>
                this.#runController.observeRun({
                    userName: userName || new UmbLocalizationController(this).term("uaiChat_approvalSomeone"),
                }),
            refresh: async () => (await this.#store?.refresh()) ?? true,
            lostAccess: () => {
                this.#leaveLive();
                // Someone who left has been told so already.
                if (!uaiIsLeaving(this.#openId, this.#project?.id)) {
                    this.#hub?.notify("uaiCopilotWorkspace_accessRemoved");
                }
                navigateToWorkspacePath(UAI_COPILOT_WORKSPACE_SECTION_PATH);
            },
        };
    }

    async #reloadThread(): Promise<void> {
        const id = this.#openId;
        await this.#runController.reloadMessages();
        // A reload also recovers from a first load that failed.
        if (id && id === this.#openId && !this.#runController.isRunning) {
            this.#historyLoaded.setValue(true);
            await this.#sendFirstMessage();
        }
    }

    /** Owners and collaborators of the open chat watch it; drafts, viewers and everyone else don't. */
    #syncLive(): void {
        const hub = this.#hub;
        if (!hub || !this.#watch) return;
        const conversation = this.#conversation;
        const id = this.#openId;
        if (!id || conversation?.id !== id) return;

        const isMember = conversation.access === "Owner" || conversation.access === "Collaborator";
        if (!isMember) {
            // Lowered to Viewer: nothing held for this chat can be sent any more.
            if (this.#liveId === id) {
                // Dropped first: leaving sends a message whose turn is waiting.
                hub.queue.drop(id);
                this.#leaveLive();
                void this.#reloadThread().catch(() => {});
            }
            return;
        }

        if (this.#liveId !== id) {
            this.#leaveLive();
            this.#liveId = id;
            this.#watcherRemoval = hub.addWatcher();
            this.#unregisterQueue = hub.queue.register(id, {
                isBusy: () => this.#runController.isRunning || !this.#historyLoaded.getValue(),
                send: (item) => this.#sendQueued(item),
                openApprovalIds: () => this.#runController.openApprovalCallIds,
                recheckApproval: () => void this.#runController.reloadMessages().catch(() => {}),
            });
            this.#queueSubscription = hub.queue.items$(id).subscribe(() => this.#emitQueue());
        }
        this.#watch.open(id, conversation.projectId, this.#initialLoad);
        this.#emitQueue();
    }

    #leaveLive(): void {
        this.#watch?.close();
        this.#queueSubscription?.unsubscribe();
        this.#queueSubscription = undefined;
        this.#watcherRemoval?.();
        this.#unregisterQueue?.();
        this.#watcherRemoval = this.#unregisterQueue = undefined;
        this.#liveId = undefined;
        this.#queued.next(undefined);
    }

    #isShared(): boolean {
        return (
            this.#conversation?.access === "Collaborator" ||
            !!this.#conversation?.hasActiveShares ||
            !!this.#project?.hasActiveShares
        );
    }

    // A list, even an empty one, keeps the composer open during a run. A private chat keeps the old behaviour.
    #emitQueue(): void {
        const hub = this.#hub;
        if (!hub || !this.#liveId) return;
        const items = hub.queue.items(this.#liveId);
        const open = items.length > 0 || (hub.connection.isConnected && this.#isShared());
        if (!open && this.#queued.getValue() === undefined) return;
        this.#queued.next(open ? items : undefined);
    }

    #onIdle(): void {
        // Deferred: the run controller is still finishing the run when it reports idle.
        queueMicrotask(() => {
            if (this.#destroyed || !this.#liveId) return;
            this.#watch?.chatIdle();
            this.#hub?.queue.chatIdle(this.#liveId);
        });
    }

    #sendQueued(item: UaiQueueItem): void {
        this.#runController.sendUserMessage(item.content, [], item.contentParts, item.id);
    }

    /** Takes over a failed run that the thread shouldn't show as an error. */
    #handleRunRefused(error: Error, message: UaiChatMessage | undefined): boolean {
        if ((error as { status?: number }).status !== undefined) this.#watch?.ownRunRefused();
        const id = this.#openId;
        const hub = this.#hub;
        return uaiHandleRunRefused(error, message, {
            conversationId: id,
            canQueue: !!hub && this.#liveId === id && hub.connection.isConnected,
            queue: hub?.queue,
            seenRequests: (messageId) =>
                this.#sentSeeing?.messageId === messageId ? this.#sentSeeing.seenRequests : undefined,
            reload: () => void this.#reloadThread().catch(() => {}),
            checkAccess: () =>
                void this.#store?.refresh().then((readable) => {
                    if (!readable) this.#watchedChat().lostAccess();
                }),
            notify: (termKey) => hub?.notify(termKey),
        });
    }

    userTyping(): void {
        if (this.#isShared()) this.#watch?.userTyping();
    }

    editQueuedMessage(id: string): UaiQueuedDraft | undefined {
        return this.#liveId ? this.#hub?.queue.edit(this.#liveId, id) : undefined;
    }

    deleteQueuedMessage(id: string): void {
        if (this.#liveId) this.#hub?.queue.remove(this.#liveId, id);
    }

    respondToApprovals(answers: UaiApprovalAnswer[]): void {
        this.#runController.respondToApprovals(answers);
    }

    /**
     * Loads the agent catalog. Memoised: the view fires this once on mount without awaiting it, and
     * `#syncTarget` awaits the *same* promise before loading a persisted conversation's history, so
     * {@link toDisplayMessages}'s agent-name lookup (via the strategy's `getAgentNames` closure) always
     * sees the loaded catalog rather than racing it. Safe to call again after the first load resolves —
     * callers that want a fresh fetch should go through `#agentRepository` directly.
     */
    loadAgents(): Promise<void> {
        return (this.#agentsReady ??= this.#fetchAgents());
    }

    async #fetchAgents(): Promise<void> {
        this.#agentsLoading.setValue(true);
        await this.#agentRepository.initialize();
        this.#agentsLoading.setValue(false);
    }

    /**
     * Re-keys the run controller to the store's current target — a persisted conversation (reset the
     * thread to a conversation-scoped client, load its history, then replay a draft's stashed first turn)
     * or a fresh draft (empty thread). No-op for the target already keyed. The real agent is resolved
     * server-side, so a synthetic per-target agent id is only used to force a client/thread reset.
     */
    async #syncTarget(target: UaiConversationTarget): Promise<void> {
        // The store's initial target is "nothing open yet" (not a draft, no id) — ignore it; the route
        // sets a real target moments later.
        if (!target.isDraft && !target.id) return;
        const key = targetKey(target);
        if (key === this.#currentTargetKey) return;
        this.#currentTargetKey = key;
        this.#creating = false;
        // Reset immediately (synchronously, before the async history load below) so a send racing the
        // target change is blocked by the composer gate rather than falling through with a stale/zeroed
        // `#persisted` boundary. Re-checked against `key` after the await so a target change that lands
        // while this load is in flight doesn't have a now-stale load flip it back to true.
        this.#historyLoaded.setValue(false);

        this.#runController.abortRun();
        this.#leaveLive();
        this.#giveUpFirstMessage();
        this.#openId = target.isDraft ? undefined : target.id;

        if (target.isDraft) {
            this.#strategy.setConversationId(undefined);
            this.#runController.setAgent({ id: "conversation:new", name: "Workspace", alias: "workspace" });
            await this.#runController.loadInitialMessages();
            if (this.#currentTargetKey === key) this.#historyLoaded.setValue(true);
            return;
        }

        const id = target.id!;
        // If this open is the promotion of a draft, this is the turn stashed before navigation.
        const message = takePendingFirstMessage(id);
        this.#firstMessage = message && { id, message };
        this.#strategy.setConversationId(id);
        this.#runController.setAgent({ id: `conversation:${id}`, name: "Workspace", alias: "workspace" });
        // Wait for the agent catalog before loading history: the strategy's `loadInitial()` resolves each
        // stored message's agent name from the catalog a single time, at the moment it's called (see
        // `toDisplayMessages`) — if history won the race, names would be empty and never re-mapped. The
        // view already kicked `loadAgents()` off on mount (unawaited); this joins that same in-flight
        // load rather than firing a second one. Draft conversations have no history to name, so that
        // branch above stays unblocked.
        this.#initialLoad = new Promise<void>((resolve) => (this.#startLoad = resolve));
        await this.loadAgents();
        // The target may have changed again while that load was in flight (the user opened another
        // conversation before the agent catalog resolved) — a stale load has nothing left to populate for
        // this (abandoned) key, so bail out before firing an extra, pointless history fetch.
        if (this.#currentTargetKey !== key) return;
        const load = this.#runController.loadInitialMessages();
        // A watch that started while the agents loaded waits for this load too.
        void load.catch(() => {}).finally(() => this.#startLoad?.());
        this.#initialLoad = load;
        this.#syncLive();
        try {
            await load;
        } catch (error) {
            // The composer stays closed; reopening the chat or a reconnect loads it again.
            console.error("[CopilotWorkspace] Couldn't load the chat.", (error as Error)?.name);
            if (this.#firstMessage) this.#hub?.notify("uaiCopilotWorkspace_firstMessageWaiting");
            return;
        }
        if (this.#currentTargetKey === key) this.#historyLoaded.setValue(true);
        if (this.#liveId === id) this.#hub?.queue.chatIdle(id);

        await this.#sendFirstMessage();
    }

    /**
     * Sends a draft's first message once the (empty) history has loaded, so the send appends onto it. A
     * failed send is caught: callers don't handle a rejection, and the message is already in the thread.
     */
    async #sendFirstMessage(): Promise<void> {
        const pending = this.#firstMessage;
        if (!pending || pending.id !== this.#openId || !this.#historyLoaded.getValue()) return;
        this.#firstMessage = undefined;
        try {
            await this.sendUserMessage(pending.message.content, pending.message.contentParts);
        } catch (error) {
            console.error("[CopilotWorkspace] Failed to replay the draft's first message.", error);
        }
    }

    /** The chat is being left with its first message unsent, so say so. */
    #giveUpFirstMessage(): void {
        if (!this.#firstMessage) return;
        this.#firstMessage = undefined;
        this.#hub?.notify("uaiCopilotWorkspace_firstMessageLost");
    }

    /** Resolves which picker option should be selected from the conversation's stored agent choice. */
    #resolveSelectedAgent(available: UaiWorkspaceAgentItem[]): UaiWorkspaceAgentItem | undefined {
        const stored = this.#conversation?.agentIdOrAlias ?? undefined;
        if (stored && stored !== "auto") {
            const match = available.find((a) => a.id === stored || a.alias === stored);
            if (match) return match;
        }
        return available.find((a) => a.id === AUTO_AGENT.id) ?? available[0];
    }

    selectAgent(agentId: string | undefined): void {
        // Members can't change the chat's agent.
        if (this.#conversation?.access === "Collaborator") return;
        const agent = agentId ? this.#agents.getValue().find((a) => a.id === agentId) : undefined;
        this.#selectedAgent.setValue(agent);

        // Write the choice onto the conversation so the server resolves it next turn. No draft special
        // case: the store buffers it on a draft and PUTs it on a saved conversation.
        this.#store?.setAgentIdOrAlias(!agent || agent.id === AUTO_AGENT.id ? "auto" : agent.id);
    }

    respondToHitl(response: string): void {
        this.#hitlContext.respond(response);
    }

    async sendUserMessage(content: string, contentParts?: UaiInputContent[]): Promise<void> {
        // A draft has no conversation yet — create it now (only the first message persists a conversation),
        // then hand the turn to the freshly-opened real view to stream.
        if (this.#store?.isDraft()) {
            await this.#createFromDraftAndHandoff(content, contentParts);
            return;
        }
        // Title an untitled conversation from its first message (fire-and-forget; doesn't delay the send).
        this.#maybeAutoTitle(content);
        // Looked at now: sending takes an approval card away.
        const shown = this.#shownRequestIds();
        const seenRequests = shown.length ? shown : undefined;
        if (this.#mustQueue()) {
            this.#hub!.queue.add(this.#liveId!, content, contentParts, undefined, seenRequests);
            return;
        }
        // Kept in case the send is refused and has to be queued.
        const messageId = seenRequests ? crypto.randomUUID() : undefined;
        this.#sentSeeing = messageId ? { messageId, seenRequests: seenRequests! } : undefined;
        // Project context is injected server-side from the conversation; no client context needed.
        this.#runController.sendUserMessage(content, [], contentParts, messageId);
    }

    // The approval requests waiting for this user that the chat shows, on a live card or in the thread.
    #shownRequestIds(): string[] {
        let inThread: string[] = [];
        for (const message of this.#runController.messages) {
            // Their own later message cancelled what came before it, though the thread may not say so yet.
            if (message.role === "user" && message.sender?.isCurrentUser !== false) inThread = [];
            for (const approval of message.toolApprovals ?? []) {
                if (approval.status === "Waiting" && approval.isCurrentUser) inThread.push(approval.toolCallId);
            }
        }
        return [...new Set([...inThread, ...this.#runController.openApprovalCallIds])];
    }

    // While a reply runs, or others wait, a message waits its turn. Without the hub it is sent as before.
    #mustQueue(): boolean {
        const hub = this.#hub;
        if (!hub || !this.#liveId) return false;
        if (this.#runController.isRunning) return this.#queued.getValue() !== undefined;
        return hub.connection.isConnected && (this.#replyObserved || hub.queue.items(this.#liveId).length > 0);
    }

    /**
     * Promotes the draft on its first message: the store persists everything buffered on it (project,
     * agent, and its own contexts and resources) in one create, then the turn — the only thing that
     * *can't* be persisted — is stashed across the navigation. Opening that route remounts the workspace,
     * re-keys a fresh chat context via the store target, and replays the stashed turn, so the message
     * streams through the normal path.
     */
    async #createFromDraftAndHandoff(content: string, contentParts?: UaiInputContent[]): Promise<void> {
        if (this.#creating) return;
        this.#creating = true;

        const id = await this.#store?.commitDraft(deriveConversationTitle(content) || undefined);
        if (!id) {
            // Create failed: stay in draft so the user can retry with what they attached still intact.
            this.#creating = false;
            this.#returnedDraft.next({ text: content, contentParts });
            return;
        }

        // The user navigated away while the create was in flight; don't yank them back to it.
        if (this.#destroyed) return;

        stashPendingFirstMessage(id, { content, contentParts });
        navigateToWorkspacePath(copilotWorkspaceConversationPath(id));
    }

    /**
     * On the first message of an untitled conversation, derives a title from it and persists it via the
     * store (which updates the shared conversation state → the menu refreshes). Guards against re-titling.
     */
    #maybeAutoTitle(content: string): void {
        const conversation = this.#conversation;
        // Only the owner can rename.
        if (!conversation || conversation.title?.trim() || conversation.access === "Collaborator") return;
        const title = deriveConversationTitle(content);
        if (title) this.#store?.rename(title);
    }

    abortRun(): void {
        this.#runController.abortRun();
    }

    regenerateLastMessage(): Promise<void> {
        return this.#runController.regenerateLastMessage();
    }

    override destroy(): void {
        // Flagged before the base tears the controllers down, so a draft promotion still in flight knows
        // the user has left and skips its navigation.
        this.#destroyed = true;
        this.#giveUpFirstMessage();
        this.#leaveLive();
        this.#watch?.destroy();
        this.#hubSubscriptions.forEach((subscription) => subscription.unsubscribe());
        super.destroy();
    }
}

export const UAI_COPILOT_WORKSPACE_CHAT_CONTEXT = new UmbContextToken<UaiCopilotWorkspaceChatContext>(
    "UaiCopilotWorkspaceChatContext",
    undefined,
    (context): context is UaiCopilotWorkspaceChatContext =>
        (context as UaiCopilotWorkspaceChatContext).IS_COPILOT_WORKSPACE_CONTEXT,
);

export default UaiCopilotWorkspaceChatContext;
