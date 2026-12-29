import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { UaiCollaborativeQueue, type UaiQueueChat, type UaiQueueItem } from "./collaborative-queue.controller.js";
import { FakeHub } from "./fake-hub.js";

const CHAT = "chat-1";
const ME = "me";

const flush = () => vi.advanceTimersByTimeAsync(0);

function serverItem(id: string, senderUserKey = ME, content = "text") {
    return { id, senderUserKey, senderName: senderUserKey === ME ? "Me" : "Sam", content, dateQueued: "" };
}

function hubError(text: string) {
    return new Error(`An unexpected error occurred invoking 'Queue' on the server. HubException: ${text}`);
}

describe("UaiCollaborativeQueue", () => {
    let hub: FakeHub;
    let sent: UaiQueueItem[];
    let detached: ReturnType<typeof vi.fn>;
    let notify: ReturnType<typeof vi.fn>;
    let queue: UaiCollaborativeQueue;
    let busy: boolean;
    let chat: UaiQueueChat;
    let list: Array<{ id: string; text: string; isCurrentUser: boolean }>;

    const yourTurn = (itemId: string) => queue.yourTurn(CHAT, itemId);

    afterEach(() => vi.useRealTimers());

    beforeEach(() => {
        vi.useFakeTimers();
        hub = new FakeHub();
        sent = [];
        busy = false;
        detached = vi.fn(async () => ({ outcome: "sent" }));
        notify = vi.fn();
        queue = new UaiCollaborativeQueue(hub, { sendDetached: detached as never, notify });
        chat = { isBusy: () => busy, send: (item) => sent.push(item) };
        queue.items$(CHAT).subscribe((items) => (list = items));
    });

    const add = async (content = "hello") => {
        const id = queue.add(CHAT, content);
        await flush();
        return id;
    };

    it("queues the message on the server under its own id", async () => {
        const id = await add();
        expect(hub.named("Queue")[0].args).toEqual([CHAT, { id, content: "hello" }]);
        expect(list).toMatchObject([{ id, text: "hello", isCurrentUser: true }]);
    });

    it("sends a turn that arrives before Queue has returned", async () => {
        queue.register(CHAT, chat);
        hub.handlers.Queue = () => new Promise(() => {});
        const id = queue.add(CHAT, "hello");
        yourTurn(id);
        expect(sent.map((i) => i.id)).toEqual([id]);
        expect(list).toEqual([]);
    });

    it("sends once when the turn is repeated", async () => {
        queue.register(CHAT, chat);
        const id = await add();
        yourTurn(id);
        yourTurn(id);
        expect(sent).toHaveLength(1);
        expect(hub.named("Unqueue")).toHaveLength(0);
    });

    it("unqueues a turn for a message it does not hold", () => {
        yourTurn("gone");
        expect(hub.named("Unqueue")[0].args).toEqual([CHAT, "gone"]);
    });

    it("never queues an id again once its send has started", async () => {
        queue.register(CHAT, chat);
        const id = await add();
        yourTurn(id);
        hub.connected.next(false);
        hub.connected.next(true);
        queue.serverQueue(CHAT, []);
        await flush();
        expect(hub.named("Queue")).toHaveLength(1);
    });

    it("keeps a message queued when its send is refused with 409, and sends it on the next turn", async () => {
        queue.register(CHAT, chat);
        const id = await add();
        yourTurn(id);
        queue.sendRefused(CHAT, id);
        expect(list.map((i) => i.id)).toEqual([id]);
        yourTurn(id);
        expect(sent).toHaveLength(2);
    });

    it("queues a refused message again, in case the hub reconnected while it was being sent", async () => {
        queue.register(CHAT, chat);
        const id = await add();
        yourTurn(id);
        queue.sendRefused(CHAT, id);
        await flush();
        expect(hub.named("Queue")).toHaveLength(2);
    });

    describe.each(["failed", "busy"])("a detached send that ends %s after the chat was dropped", (outcome) => {
        beforeEach(async () => {
            let done!: (result: unknown) => void;
            detached.mockImplementationOnce(() => new Promise((resolve) => (done = resolve)));
            yourTurn(await add());
            queue.drop(CHAT);
            done({ outcome });
            await flush();
        });

        it("doesn't bring the message back", () => {
            expect(list).toEqual([]);
        });

        it("says it wasn't sent", () => {
            expect(notify.mock.calls).toEqual([["lost", undefined]]);
        });
    });

    it("unqueues a message whose send failed for another reason", async () => {
        queue.register(CHAT, chat);
        const id = await add();
        yourTurn(id);
        queue.sendFailed(CHAT, id);
        expect(hub.named("Unqueue")[0].args).toEqual([CHAT, id]);
        expect(list).toEqual([]);
    });

    it("hands an edited message back and never sends it", async () => {
        queue.register(CHAT, chat);
        const id = await add();
        expect(queue.edit(CHAT, id)).toEqual({ text: "hello", contentParts: undefined });
        yourTurn(id);
        expect(sent).toHaveLength(0);
    });

    it("cannot edit a message whose turn has started", async () => {
        queue.register(CHAT, chat);
        const id = await add();
        yourTurn(id);
        expect(queue.edit(CHAT, id)).toBeUndefined();
    });

    it("removes a deleted message here and on the server", async () => {
        const id = await add();
        queue.remove(CHAT, id);
        expect(list).toEqual([]);
        expect(hub.named("Unqueue")[0].args).toEqual([CHAT, id]);
    });

    it("waits for a busy chat before sending", async () => {
        queue.register(CHAT, chat);
        busy = true;
        const id = await add();
        yourTurn(id);
        expect(sent).toHaveLength(0);
        busy = false;
        queue.chatIdle(CHAT);
        expect(sent.map((i) => i.id)).toEqual([id]);
    });

    it("sends by itself when the chat is not open", async () => {
        const id = await add();
        yourTurn(id);
        expect(detached).toHaveBeenCalledWith(CHAT, expect.objectContaining({ id, content: "hello" }));
    });

    it("keeps the text and tells the user when a detached send fails", async () => {
        detached.mockResolvedValue({ outcome: "failed" });
        const id = await add();
        yourTurn(id);
        await flush();
        expect(list.map((i) => i.id)).toEqual([id]);
        expect(notify).toHaveBeenCalled();
    });

    it("keeps a detached message queued after a 409", async () => {
        detached.mockResolvedValueOnce({ outcome: "busy" });
        const id = await add();
        yourTurn(id);
        await flush();
        yourTurn(id);
        expect(detached).toHaveBeenCalledTimes(2);
    });

    it("queues the same ids again after a reconnect", async () => {
        const id = await add();
        hub.connected.next(false);
        hub.connected.next(true);
        await flush();
        expect(hub.named("Queue").map((c) => (c.args[1] as { id: string }).id)).toEqual([id, id]);
    });

    it("queues again a message the server dropped", async () => {
        await add();
        queue.serverQueue(CHAT, []);
        await flush();
        expect(hub.named("Queue")).toHaveLength(2);
    });

    it("keeps a refused message, tells the user why, and does not retry it", async () => {
        hub.handlers.Queue = () => Promise.reject(hubError("The queue is full."));
        const id = await add();
        queue.serverQueue(CHAT, []);
        await flush();
        expect(notify).toHaveBeenCalledWith("refused", "The queue is full.");
        expect(list.map((i) => i.id)).toEqual([id]);
        expect(hub.named("Queue")).toHaveLength(1);
    });

    it("does not post content the server would refuse as too long", async () => {
        await add("x".repeat(16001));
        expect(hub.named("Queue")).toHaveLength(0);
        expect(notify).toHaveBeenCalledWith("tooLong", undefined);
    });

    it("shows another person's message without buttons", () => {
        queue.serverQueue(CHAT, [serverItem("a", "sam", "theirs")]);
        expect(list).toMatchObject([{ id: "a", text: "theirs", isCurrentUser: false }]);
    });

    it("gives no buttons to the user's own message held in another tab", () => {
        queue.serverQueue(CHAT, [serverItem("a")]);
        expect(list).toMatchObject([{ id: "a", isCurrentUser: false }]);
    });

    it("ignores a watch result older than a queue message received meanwhile", () => {
        const version = queue.version(CHAT);
        queue.serverQueue(CHAT, [serverItem("new", "sam")]);
        queue.seed(CHAT, [serverItem("old", "sam")], version);
        expect(list.map((i) => i.id)).toEqual(["new"]);
    });

    it("says why when a held message may no longer be queued after access changes", async () => {
        await add();
        hub.handlers.Queue = () => Promise.reject(hubError("You don't have access to this chat."));
        queue.recheck(CHAT);
        await flush();
        expect(notify).toHaveBeenCalledWith("refused", "You don't have access to this chat.");
    });

    it("drops what it holds and tells the user when access is lost", async () => {
        queue.register(CHAT, chat);
        const id = await add();
        queue.drop(CHAT);
        yourTurn(id);
        expect(sent).toHaveLength(0);
        expect(list).toEqual([]);
        expect(notify).toHaveBeenCalledWith("lost", undefined);
    });

    describe("while the user's approval request waits", () => {
        let approving: boolean;
        let recheck: ReturnType<typeof vi.fn>;
        const held = (id: string) => ({ ...serverItem(id), waitingForApproval: true });

        beforeEach(() => {
            approving = false;
            recheck = vi.fn();
            chat.openApprovalIds = () => (approving ? ["call-1"] : []);
            chat.recheckApproval = recheck;
            queue.register(CHAT, chat);
        });

        it("marks its own held message as waiting", async () => {
            const id = await add();
            queue.serverQueue(CHAT, [held(id)]);
            expect(list).toMatchObject([{ id, waitingForApproval: true }]);
        });

        it("drops a turn it was keeping once the server holds the message", async () => {
            const id = await add();
            busy = true;
            yourTurn(id);
            queue.serverQueue(CHAT, [held(id)]);
            busy = false;
            queue.chatIdle(CHAT);
            expect(sent).toEqual([]);
        });

        it("drops a turn it was keeping when a run of its own starts", async () => {
            const id = await add();
            busy = true;
            yourTurn(id);
            queue.ownRunStarted(CHAT);
            busy = false;
            queue.chatIdle(CHAT);
            expect(sent).toEqual([]);
        });

        it("doesn't send a kept turn over an approval card", async () => {
            const id = await add();
            busy = true;
            yourTurn(id);
            busy = false;
            approving = true;
            queue.chatIdle(CHAT);
            expect(sent).toEqual([]);
        });

        it("doesn't send a turn over an approval card", async () => {
            const id = await add();
            approving = true;
            yourTurn(id);
            expect(sent).toEqual([]);
        });

        it("sends the older message over the card when a newer one was typed after seeing it", async () => {
            const older = await add("older");
            queue.add(CHAT, "newer", undefined, "newer", ["call-1"]);
            approving = true;
            yourTurn(older);
            expect(sent.map((i) => i.id)).toEqual([older]);
        });

        it("doesn't send over a card for a request typed before", async () => {
            const older = await add("older");
            queue.add(CHAT, "newer", undefined, "newer", ["call-0"]);
            approving = true;
            yourTurn(older);
            expect(sent).toEqual([]);
        });

        it("keeps a turn a card stood in the way of, and sends once the card clears", async () => {
            const id = await add();
            approving = true;
            yourTurn(id);
            approving = false;
            queue.chatIdle(CHAT);
            expect(sent.map((i) => i.id)).toEqual([id]);
        });

        it("tells the server a turn a card stood in the way of wasn't missed, and looks at the card again", async () => {
            const id = await add();
            approving = true;
            yourTurn(id);
            expect([hub.named("Defer").map((call) => call.args), recheck.mock.calls.length]).toEqual([[[CHAT, id]], 1]);
        });

        it("doesn't send a kept turn over the card when the chat is left", async () => {
            const id = await add();
            queue.register(CHAT, chat)();
            approving = true;
            const leave = queue.register(CHAT, chat);
            yourTurn(id);
            leave();
            await flush();
            expect(detached).not.toHaveBeenCalled();
        });

        it("tells the server it was typed after seeing the request, also when queued again", async () => {
            const id = queue.add(CHAT, "newer", undefined, "newer", ["call-1"]);
            await flush();
            queue.serverQueue(CHAT, []);
            await flush();
            expect(hub.named("Queue").map((call) => call.args[1])).toEqual([
                { id, content: "newer", seenRequests: ["call-1"] },
                { id, content: "newer", seenRequests: ["call-1"] },
            ]);
        });
    });
});
