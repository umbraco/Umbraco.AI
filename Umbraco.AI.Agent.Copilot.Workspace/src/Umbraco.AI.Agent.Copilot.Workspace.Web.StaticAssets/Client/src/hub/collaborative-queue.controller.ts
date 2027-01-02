import { BehaviorSubject, type Observable } from "@umbraco-cms/backoffice/external/rxjs";
import type { UaiInputContent, UaiQueuedDraft, UaiQueuedMessage } from "@umbraco-ai/agent-ui";
import { uaiHubRefusal, type UaiHubQueuedMessage, type UaiWorkspaceHub } from "./hub.types.js";

/** The server's limit on a queued message. Longer text is refused. */
const MAX_CONTENT_LENGTH = 16000;

/** A message this tab holds until its turn. */
export interface UaiQueueItem {
    id: string;
    content: string;
    contentParts?: UaiInputContent[];
}

/** An open chat that can send its own queued messages. */
export interface UaiQueueChat {
    /** True while it can't send: a run of its own is in flight, or its history isn't loaded. */
    isBusy(): boolean;
    send(item: UaiQueueItem): void;
    /** The tool calls of the approval card that is up, which sending a message would cancel. */
    openApprovalIds?(): string[];
    /** Looks again at whether the card's request still waits, and takes the card down if not. */
    recheckApproval?(): void;
}

/** Why the user has to be told about a queued message. */
export type UaiQueueNotice = "refused" | "tooLong" | "sendFailed" | "replyFailed" | "lost";

export interface UaiQueueOptions {
    /** Sends a message of a chat that isn't open. `busy` means another run holds the chat. */
    sendDetached(
        conversationId: string,
        item: UaiQueueItem,
    ): Promise<{ outcome: "sent" | "busy" | "failed" | "replyFailed" }>;
    notify(notice: UaiQueueNotice, detail: string | undefined): void;
}

interface Held extends UaiQueueItem {
    /** Refused or failed: it waits for the user to edit or delete it. */
    stuck: boolean;
    /** Its turn came while the chat couldn't send. */
    turn: boolean;
    /** The user's waiting approval requests on screen when it was typed, so it may cancel those. */
    seenRequests?: string[];
}

interface Chat {
    held: Map<string, Held>;
    /** Messages whose send has started. They are never queued again. */
    sent: Map<string, Held>;
    server: UaiHubQueuedMessage[];
    version: number;
    open?: UaiQueueChat;
    items$: BehaviorSubject<UaiQueuedMessage[]>;
}

/**
 * The messages this tab holds for chats that are busy, and what the server says is queued. It lives as long
 * as the tab, so a queued message survives moving between chats.
 */
export class UaiCollaborativeQueue {
    #hub: UaiWorkspaceHub;
    #options: UaiQueueOptions;
    #chats = new Map<string, Chat>();
    #wasConnected: boolean;

    constructor(hub: UaiWorkspaceHub, options: UaiQueueOptions) {
        this.#hub = hub;
        this.#options = options;
        this.#wasConnected = hub.isConnected;
        hub.connected$.subscribe((connected) => {
            const reconnected = connected && !this.#wasConnected;
            this.#wasConnected = connected;
            if (reconnected) this.#queueAllAgain();
        });
    }

    /** Whether anything this tab holds still waits, which is a reason to stay connected. */
    get isHolding(): boolean {
        return [...this.#chats.values()].some((chat) => chat.held.size > 0);
    }

    items$(conversationId: string): Observable<UaiQueuedMessage[]> {
        return this.#chat(conversationId).items$.asObservable();
    }

    items(conversationId: string): UaiQueuedMessage[] {
        return this.#chat(conversationId).items$.value;
    }

    /** Registers the open chat. Returns the call that takes it out again. */
    register(conversationId: string, open: UaiQueueChat): () => void {
        const chat = this.#chat(conversationId);
        chat.open = open;
        return () => {
            if (chat.open !== open) return;
            chat.open = undefined;
            // A turn the chat couldn't take is sent without it, unless that would cancel a request.
            const blocked = this.#wouldCancelApproval(chat, open);
            for (const item of chat.held.values()) {
                if (!item.turn) continue;
                if (blocked) {
                    item.turn = false;
                    this.#defer(conversationId, item.id);
                } else {
                    void this.#sendDetached(conversationId, item);
                }
            }
        };
    }

    add(
        conversationId: string,
        content: string,
        contentParts?: UaiInputContent[],
        id: string = crypto.randomUUID(),
        seenRequests?: string[],
    ) {
        const chat = this.#chat(conversationId);
        const item: Held = { id, content, contentParts, stuck: false, turn: false, seenRequests };
        chat.sent.delete(id);
        chat.held.set(id, item);
        this.#emit(chat);
        void this.#queueOnServer(conversationId, item);
        return id;
    }

    /** Takes the user's own message back. Undefined once its send has started. */
    edit(conversationId: string, id: string): UaiQueuedDraft | undefined {
        const item = this.#chat(conversationId).held.get(id);
        if (!item) return undefined;
        this.remove(conversationId, id);
        return { text: item.content, contentParts: item.contentParts };
    }

    remove(conversationId: string, id: string): void {
        const chat = this.#chat(conversationId);
        if (!chat.held.delete(id)) return;
        chat.server = chat.server.filter((item) => item.id !== id);
        this.#emit(chat);
        this.#unqueue(conversationId, id);
    }

    /** Changes with every queue the server sends, to tell whether a `Watch` result is older. */
    version(conversationId: string): number {
        return this.#chat(conversationId).version;
    }

    /** The queue from a `Watch` result, ignored when a newer one arrived while it was pending. */
    seed(conversationId: string, queue: UaiHubQueuedMessage[], version: number): void {
        if (this.#chat(conversationId).version === version) this.serverQueue(conversationId, queue);
    }

    serverQueue(conversationId: string, queue: UaiHubQueuedMessage[]): void {
        const chat = this.#chat(conversationId);
        chat.server = queue;
        chat.version++;
        // A turn that came for a message the server now holds is out of date.
        for (const item of queue) {
            const held = item.waitingForApproval ? chat.held.get(item.id) : undefined;
            if (held) held.turn = false;
        }
        this.#emit(chat);

        // One of ours that the server no longer has, without this tab taking it out: queue it again.
        const listed = new Set(queue.map((item) => item.id));
        for (const item of chat.held.values()) {
            if (!listed.has(item.id) && !item.stuck) void this.#queueOnServer(conversationId, item);
        }
    }

    yourTurn(conversationId: string, id: string): void {
        const chat = this.#chat(conversationId);
        if (chat.sent.has(id)) return;
        const item = chat.held.get(id);
        if (!item || item.stuck) {
            this.#unqueue(conversationId, id);
            return;
        }

        if (!chat.open) {
            void this.#sendDetached(conversationId, item);
        } else {
            item.turn = true;
            this.#takeTurn(conversationId, chat, item);
        }
    }

    /** The open chat can send again. */
    chatIdle(conversationId: string): void {
        const chat = this.#chat(conversationId);
        const item = [...chat.held.values()].find((held) => held.turn);
        if (item) this.#takeTurn(conversationId, chat, item);
    }

    /** A run of this tab's own has started, so turns given before it are out of date. The server gives them again. */
    ownRunStarted(conversationId: string): void {
        for (const item of this.#chat(conversationId).held.values()) item.turn = false;
    }

    /** True when this message is a queued one whose send has started. */
    isSending(conversationId: string, id: string): boolean {
        return this.#chat(conversationId).sent.has(id);
    }

    /** Another run held the chat: it goes back to waiting, and the server gives the turn again. */
    sendRefused(conversationId: string, id: string): void {
        const chat = this.#chat(conversationId);
        const item = chat.sent.get(id);
        if (!item) return;
        chat.sent.delete(id);
        chat.held.set(id, item);
        this.#emit(chat);
        // A reconnect during the send didn't queue it again.
        void this.#queueOnServer(conversationId, item);
    }

    /** The send failed for good. The chat shows why, so the message only leaves the queue. */
    sendFailed(conversationId: string, id: string): void {
        if (this.#chat(conversationId).sent.has(id)) this.#unqueue(conversationId, id);
    }

    /**
     * Access may have changed, for one chat or any. Queuing again is a no-op for a message the server still
     * has, and says why when it may no longer be queued, rather than leaving it to wait for ever.
     */
    recheck(conversationId?: string): void {
        for (const [id, chat] of this.#chats) {
            if (conversationId && id !== conversationId) continue;
            for (const item of chat.held.values()) {
                if (!item.stuck) void this.#queueOnServer(id, item);
            }
        }
    }

    /** The user can no longer send to this chat. */
    drop(conversationId: string): void {
        const chat = this.#chat(conversationId);
        const lost = chat.held.size > 0;
        chat.held.clear();
        chat.sent.clear();
        chat.server = [];
        this.#emit(chat);
        if (lost) this.#options.notify("lost", undefined);
    }

    #chat(conversationId: string): Chat {
        let chat = this.#chats.get(conversationId);
        if (!chat) {
            chat = {
                held: new Map(),
                sent: new Map(),
                server: [],
                version: 0,
                items$: new BehaviorSubject<UaiQueuedMessage[]>([]),
            };
            this.#chats.set(conversationId, chat);
        }
        return chat;
    }

    // Sends the message whose turn it is, when the open chat can. While a card stands in the way the turn is
    // kept, to use when the card clears, and the server is told it wasn't missed.
    #takeTurn(conversationId: string, chat: Chat, item: Held): void {
        const open = chat.open;
        if (!open || open.isBusy()) return;
        if (this.#wouldCancelApproval(chat, open)) {
            this.#defer(conversationId, item.id);
            open.recheckApproval?.();
            return;
        }
        this.#start(chat, item);
        open.send(item);
    }

    // A message typed with the requests on screen is meant to go anyway, and takes the older ones with it.
    #wouldCancelApproval(chat: Chat, open: UaiQueueChat): boolean {
        const ids = open.openApprovalIds?.() ?? [];
        return (
            ids.length > 0 &&
            ![...chat.held.values()].some((held) => ids.every((id) => held.seenRequests?.includes(id)))
        );
    }

    #defer(conversationId: string, id: string): void {
        if (!this.#hub.isConnected) return;
        void this.#hub.invoke("Defer", conversationId, id).catch(() => {});
    }

    #start(chat: Chat, item: Held): void {
        item.turn = false;
        chat.held.delete(item.id);
        chat.sent.set(item.id, item);
        chat.server = chat.server.filter((queued) => queued.id !== item.id);
        this.#emit(chat);
    }

    async #sendDetached(conversationId: string, item: Held): Promise<void> {
        const chat = this.#chat(conversationId);
        this.#start(chat, item);
        const { outcome } = await this.#options
            .sendDetached(conversationId, item)
            .catch(() => ({ outcome: "failed" as const }));

        // The chat was dropped while this was being sent.
        if (!chat.sent.has(item.id) && !chat.held.has(item.id)) {
            if (outcome === "busy" || outcome === "failed") this.#options.notify("lost", undefined);
            return;
        }

        if (outcome === "busy") {
            this.sendRefused(conversationId, item.id);
        } else if (outcome === "replyFailed") {
            this.#options.notify("replyFailed", undefined);
        } else if (outcome === "failed") {
            this.#unqueue(conversationId, item.id);
            // Kept here so the text isn't lost; the user edits or deletes it.
            chat.sent.delete(item.id);
            chat.held.set(item.id, { ...item, stuck: true });
            this.#emit(chat);
            this.#options.notify("sendFailed", undefined);
        }
    }

    async #queueOnServer(conversationId: string, item: Held): Promise<void> {
        // What can't be shown as text still has to be queued under something.
        const content = item.content.trim() ? item.content : uaiAttachmentNames(item.contentParts).join(", ") || "...";
        if (content.length > MAX_CONTENT_LENGTH) {
            item.stuck = true;
            this.#options.notify("tooLong", undefined);
            return;
        }
        if (!this.#hub.isConnected) {
            this.#hub.want();
            return;
        }

        try {
            await this.#hub.invoke("Queue", conversationId, {
                id: item.id,
                content,
                ...(item.seenRequests?.length ? { seenRequests: item.seenRequests } : {}),
            });
        } catch (error) {
            const refusal = uaiHubRefusal(error);
            // A lost connection is retried on reconnect.
            if (refusal === undefined || !this.#chat(conversationId).held.has(item.id)) return;
            item.stuck = true;
            this.#options.notify("refused", refusal);
        }
    }

    #queueAllAgain(): void {
        for (const [conversationId, chat] of this.#chats) {
            chat.server = [];
            this.#emit(chat);
            for (const item of chat.held.values()) {
                if (!item.stuck) void this.#queueOnServer(conversationId, item);
            }
        }
    }

    #unqueue(conversationId: string, id: string): void {
        if (!this.#hub.isConnected) return;
        void this.#hub.invoke("Unqueue", conversationId, id).catch(() => {});
    }

    #emit(chat: Chat): void {
        const listed = new Set(chat.server.map((item) => item.id));

        const fromServer = chat.server
            .filter((item) => !chat.sent.has(item.id))
            .map((item): UaiQueuedMessage => {
                const held = chat.held.get(item.id);
                return held
                    ? toQueued(held, item.waitingForApproval)
                    : {
                          id: item.id,
                          text: item.content,
                          // Only the tab holding a message can edit or delete it, so it shows like anyone's.
                          senderName: item.senderName,
                          isCurrentUser: false,
                      };
            });

        const unlisted = [...chat.held.values()].filter((item) => !listed.has(item.id)).map((item) => toQueued(item));
        chat.items$.next([...fromServer, ...unlisted]);
    }
}

function toQueued(item: Held, waitingForApproval?: boolean): UaiQueuedMessage {
    const attachmentNames = uaiAttachmentNames(item.contentParts);
    return {
        id: item.id,
        text: item.content,
        attachmentNames: attachmentNames.length ? attachmentNames : undefined,
        isCurrentUser: true,
        ...(waitingForApproval ? { waitingForApproval } : {}),
    };
}

function uaiAttachmentNames(parts: UaiInputContent[] | undefined): string[] {
    return (parts ?? []).flatMap((part) => {
        const name = (part as { metadata?: { filename?: unknown } }).metadata?.filename;
        return part.type !== "text" && typeof name === "string" ? [name] : [];
    });
}
