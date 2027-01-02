import { BehaviorSubject, type Subscription } from "@umbraco-cms/backoffice/external/rxjs";
import type { UaiChatMessage, UaiObservedRun } from "@umbraco-ai/agent-ui";
import type { UaiCollaborativeQueue } from "./collaborative-queue.controller.js";
import {
    uaiHubRefusal,
    uaiSameKey,
    type UaiHubActiveRun,
    type UaiHubEvent,
    type UaiHubSentMessage,
    type UaiHubWatchState,
    type UaiWorkspaceHub,
} from "./hub.types.js";

/** A typist is hidden this long after their last signal. */
const TYPING_HIDE_MS = 6000;
const TYPING_SEND_MS = 1000;
/** How long after sending a request its `runStarted` can still be taken as this tab's own. */
const OWN_RUN_MS = 30000;

/** What the watch needs from the open chat. */
export interface UaiWatchedChat {
    /** A run of this user's own is in flight, or one waits for their approval. */
    readonly isRunning: boolean;
    /** Others can write to it. */
    readonly isShared: boolean;
    /** Its stored messages have been read. */
    readonly isLoaded: boolean;
    /** Replaces the thread with the stored messages. */
    reload(): Promise<void>;
    observeRun(userName: string): UaiObservedRun | undefined;
    /** Reads the conversation again. False when the user can no longer read it. */
    refresh(): Promise<boolean>;
    /** The user's access is gone: say so and leave the chat. */
    lostAccess(): void;
}

interface Followed {
    runId: string;
    observed?: UaiObservedRun;
    nextSeq: number;
    gap: boolean;
}

/**
 * Keeps the open chat in step with the others in it: watches it on the hub, shows their replies and typing,
 * and reads the stored messages again whenever the live stream can't be trusted.
 */
export class UaiCollaborativeWatch {
    #hub: UaiWorkspaceHub;
    #queue: UaiCollaborativeQueue;
    #chat: UaiWatchedChat;
    #currentUserKey: () => string | undefined;
    #subscriptions: Subscription[] = [];

    #conversationId?: string;
    #projectId?: string | null;
    #loaded: Promise<unknown> = Promise.resolve();
    /** Bumped whenever a sync is started or abandoned. */
    #generation = 0;
    /** Messages that arrived while `Watch` was pending; they win over its result. */
    #buffer?: UaiHubEvent[];
    #followed?: Followed;
    #ownRunIds = new Set<string>();
    #ownRequests: number[] = [];
    #reloadWhenIdle = false;
    /** Whether the chat was shared when last looked at. Unset until a sync has looked. */
    #wasShared?: boolean;

    #typists = new Map<string, { name: string; timer: ReturnType<typeof setTimeout> }>();
    #typingNames = new BehaviorSubject<string[]>([]);
    readonly typingNames$ = this.#typingNames.asObservable();
    #typedAt = 0;
    /** The queued messages already listed, so only a new one means its sender has sent. */
    #queuedIds = new Set<string>();

    constructor(
        hub: UaiWorkspaceHub,
        queue: UaiCollaborativeQueue,
        chat: UaiWatchedChat,
        currentUserKey: () => string | undefined,
    ) {
        this.#hub = hub;
        this.#queue = queue;
        this.#chat = chat;
        this.#currentUserKey = currentUserKey;

        let wasConnected = hub.isConnected;
        this.#subscriptions.push(
            hub.events$.subscribe((event) => this.#receive(event)),
            hub.connected$.subscribe((connected) => {
                if (connected === wasConnected) return;
                wasConnected = connected;
                if (connected) void this.#sync();
                else this.#disconnected();
            }),
        );
    }

    get conversationId(): string | undefined {
        return this.#conversationId;
    }

    /** Starts watching. `loaded` settles when the chat's first load is done. */
    open(conversationId: string, projectId: string | null | undefined, loaded: Promise<unknown>): void {
        this.#projectId = projectId;
        if (conversationId === this.#conversationId) {
            this.#readIfNowShared();
            return;
        }
        this.close();
        this.#conversationId = conversationId;
        this.#loaded = loaded;
        if (this.#hub.isConnected) void this.#sync();
        else this.#hub.want();
    }

    close(): void {
        const conversationId = this.#conversationId;
        if (!conversationId) return;
        this.#conversationId = undefined;
        this.#generation++;
        this.#buffer = undefined;
        this.#reloadWhenIdle = false;
        this.#wasShared = undefined;
        this.#queuedIds.clear();
        this.#ownRunIds.clear();
        this.#ownRequests = [];
        this.#endFollowed();
        this.#clearTyping();
        if (this.#hub.isConnected) void this.#hub.invoke("Unwatch", conversationId).catch(() => {});
    }

    destroy(): void {
        this.close();
        this.#subscriptions.forEach((subscription) => subscription.unsubscribe());
    }

    /** This tab is about to send a request that starts a run. */
    ownRunStarted(): void {
        this.#ownRequests.push(Date.now());
    }

    /** The request was refused, so no run of this tab's is coming. */
    ownRunRefused(): void {
        this.#ownRequests.pop();
        // A run taken for this tab's own may have been another's.
        this.#ownRunIds.clear();
    }

    chatIdle(): void {
        if (!this.#reloadWhenIdle || this.#chat.isRunning) return;
        this.#reloadWhenIdle = false;
        void this.#reload();
    }

    userTyping(): void {
        const conversationId = this.#conversationId;
        if (!conversationId || !this.#hub.isConnected || Date.now() - this.#typedAt < TYPING_SEND_MS) return;
        this.#typedAt = Date.now();
        void this.#hub.invoke("Typing", conversationId).catch(() => {});
    }

    async #sync(): Promise<void> {
        const conversationId = this.#conversationId;
        if (!conversationId) return;
        const generation = ++this.#generation;
        // A reply shown until now may have lost events.
        const wasFollowing = !!this.#followed;
        this.#endFollowed();
        const buffer: UaiHubEvent[] = [];
        this.#buffer = buffer;
        const version = this.#queue.version(conversationId);

        let state: UaiHubWatchState | undefined;
        try {
            state = await this.#hub.invoke<UaiHubWatchState>("Watch", conversationId);
        } catch (error) {
            if (generation !== this.#generation) return;
            if (uaiHubRefusal(error) !== undefined) {
                this.#buffer = undefined;
                await this.#checkAccess();
                return;
            }
        }

        await this.#loaded.catch(() => {});
        if (generation !== this.#generation) return;
        const active = state?.activeRun;
        this.#wasShared = this.#chat.isShared;
        // A private chat is only read again for a reason: that would replace what's on screen.
        if (this.#wasShared || !this.#chat.isLoaded || active || wasFollowing) await this.#reload();
        if (generation !== this.#generation) return;
        this.#buffer = undefined;

        if (state) {
            this.#queue.seed(conversationId, state.queue, version);
            state.queue.forEach((item) => this.#queuedIds.add(item.id));
        }

        const ended = buffer.some(
            (e) => (e.type === "runStarted" || e.type === "runFinished") && e.runId === active?.runId,
        );
        if (active && !ended) {
            this.#follow(active.runId, active);
            this.#gap();
            active.messages?.forEach((message) => this.#show(active, message));
        }
        buffer.forEach((event) => this.#receive(event));
    }

    // A project can load after the chat does, and only then show that others write here.
    #readIfNowShared(): void {
        if (this.#wasShared !== false || !this.#chat.isShared) return;
        this.#wasShared = true;
        void this.#reload();
    }

    #receive(event: UaiHubEvent): void {
        const conversationId = this.#conversationId;
        if (!conversationId) return;

        if (event.type === "accessRemoved") {
            if (event.conversationId) {
                if (event.conversationId === conversationId) this.#lost();
            } else if (event.projectId && event.projectId === this.#projectId) {
                // A share of the chat itself may still let them in.
                void this.#checkAccess();
            }
            return;
        }
        if (event.type === "projectChanged") {
            if (event.projectId === this.#projectId) void this.#checkAccess();
            return;
        }
        if (event.conversationId !== conversationId) return;
        if (event.type === "conversationChanged") {
            void this.#checkAccess();
            return;
        }
        if (event.type === "queueChanged") {
            for (const item of event.queue) {
                if (this.#queuedIds.has(item.id)) continue;
                this.#queuedIds.add(item.id);
                this.#clearTypist(item.senderUserKey);
            }
            return;
        }
        if (event.type === "yourTurn") return;
        if (this.#buffer) {
            this.#buffer.push(event);
            return;
        }

        switch (event.type) {
            case "typing":
                this.#showTyping(event.userKey, event.userName);
                break;
            case "runStarted":
                if (this.#takeOwnRun(event.runId, event.senderUserKey)) return;
                this.#follow(event.runId, event);
                void this.#reload();
                break;
            case "userMessage":
                if (this.#followed?.runId === event.runId) this.#show(event, event);
                break;
            case "aguiEvent":
                this.#apply(event.runId, event.seq, event.event);
                break;
            case "runFinished":
                if (this.#ownRunIds.delete(event.runId)) {
                    // The reply may have changed earlier rows, such as a request it cancelled.
                    if (!event.failed && this.#chat.isShared) void this.#reload();
                    return;
                }
                if (this.#followed?.runId === event.runId) {
                    this.#followed.observed?.end({ failed: event.failed });
                    this.#followed = undefined;
                }
                void this.#reload();
                break;
        }
    }

    // The server sends a run to its sender's connections too, so their other tabs see it.
    #takeOwnRun(runId: string, senderUserKey: string): boolean {
        if (!uaiSameKey(senderUserKey, this.#currentUserKey())) return false;
        this.#ownRequests = this.#ownRequests.filter((at) => Date.now() - at < OWN_RUN_MS);
        if (this.#ownRequests.shift() === undefined && !this.#chat.isRunning) return false;
        this.#ownRunIds.add(runId);
        return true;
    }

    #follow(runId: string, sender: Pick<UaiHubActiveRun, "senderUserKey" | "senderName">): void {
        // A run of this tab's own is already on screen.
        if (uaiSameKey(sender.senderUserKey, this.#currentUserKey()) && this.#chat.isRunning) {
            this.#ownRunIds.add(runId);
            return;
        }
        this.#clearTypist(sender.senderUserKey);
        this.#endFollowed();
        const observed = this.#chat.observeRun(sender.senderName);
        if (!observed) this.#reloadWhenIdle = true;
        this.#followed = { runId, observed, nextSeq: 1, gap: false };
    }

    #show(sender: Pick<UaiHubActiveRun, "senderUserKey" | "senderName">, sent: UaiHubSentMessage): void {
        const message: UaiChatMessage = {
            id: sent.messageId,
            role: "user",
            content: sent.text,
            timestamp: new Date(),
        };
        if (!uaiSameKey(sender.senderUserKey, this.#currentUserKey())) {
            message.sender = { name: sender.senderName, isCurrentUser: false };
        }
        if (sent.attachmentNames.length) {
            message.contentParts = [
                { type: "text", text: sent.text },
                // Only the name: the file itself is read with the saved message.
                ...sent.attachmentNames.map((filename) => ({
                    type: "document" as const,
                    source: { type: "url" as const, value: "" },
                    metadata: { filename },
                })),
            ];
        }
        this.#followed?.observed?.add(message);
    }

    #apply(runId: string, seq: number, event: unknown): void {
        if (this.#ownRunIds.has(runId)) return;
        if (this.#followed?.runId !== runId) {
            // Its start was missed.
            this.#follow(runId, { senderUserKey: "", senderName: "" });
            this.#gap();
            void this.#reload();
            return;
        }
        if (this.#followed.gap) return;
        if (seq !== this.#followed.nextSeq) {
            this.#gap();
            void this.#reload();
            return;
        }
        this.#followed.nextSeq++;
        this.#followed.observed?.apply(event);
    }

    #gap(): void {
        if (!this.#followed) return;
        this.#followed.gap = true;
        this.#followed.observed?.gap();
    }

    #endFollowed(): void {
        this.#followed?.observed?.end();
        this.#followed = undefined;
    }

    async #reload(): Promise<void> {
        if (this.#chat.isRunning) {
            this.#reloadWhenIdle = true;
            return;
        }
        try {
            await this.#chat.reload();
        } catch (error) {
            // The thread stays as it was; the next change or reconnect reads it again.
            console.error("[CopilotWorkspace] Couldn't reload the chat.", (error as Error)?.name);
        }
    }

    async #checkAccess(): Promise<void> {
        const conversationId = this.#conversationId;
        const readable = await this.#chat.refresh();
        if (!readable && conversationId === this.#conversationId) this.#lost();
    }

    #lost(): void {
        const conversationId = this.#conversationId;
        if (!conversationId) return;
        this.close();
        this.#queue.drop(conversationId);
        this.#chat.lostAccess();
    }

    #disconnected(): void {
        this.#generation++;
        this.#buffer = undefined;
        this.#ownRequests = [];
        this.#clearTyping();
    }

    #showTyping(userKey: string, name: string): void {
        if (uaiSameKey(userKey, this.#currentUserKey())) return;
        clearTimeout(this.#typists.get(userKey)?.timer);
        this.#typists.set(userKey, { name, timer: setTimeout(() => this.#clearTypist(userKey), TYPING_HIDE_MS) });
        this.#emitTyping();
    }

    #clearTypist(userKey: string): void {
        const typist = this.#typists.get(userKey);
        if (!typist) return;
        clearTimeout(typist.timer);
        this.#typists.delete(userKey);
        this.#emitTyping();
    }

    #clearTyping(): void {
        this.#typists.forEach((typist) => clearTimeout(typist.timer));
        this.#typists.clear();
        this.#emitTyping();
    }

    // Only when the names change, so the indicator doesn't flicker.
    #emitTyping(): void {
        const names = [...this.#typists.values()].map((typist) => typist.name);
        if (names.join("\n") !== this.#typingNames.value.join("\n")) this.#typingNames.next(names);
    }
}
