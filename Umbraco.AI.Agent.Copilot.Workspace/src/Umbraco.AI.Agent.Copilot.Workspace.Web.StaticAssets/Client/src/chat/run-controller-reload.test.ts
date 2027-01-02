// What a reload keeps, with the real run controller, watch and queue. Only the transport and hub are faked.
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { UaiHitlContext, UaiRunController } from "@umbraco-ai/agent-ui";
import type { AgentClientCallbacks, UaiAgentClient } from "@umbraco-ai/agent";
import type { UmbController, UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UaiCollaborativeWatch } from "../hub/collaborative-watch.controller.js";
import { UaiCollaborativeQueue } from "../hub/collaborative-queue.controller.js";
import { uaiHandleRunRefused } from "../hub/run-refused.js";
import { FakeHub } from "../hub/fake-hub.js";

function createFakeHost(): UmbControllerHost {
    const controllers = new Set<UmbController>();
    return {
        hasUmbController: (controller) => controllers.has(controller),
        getUmbControllers: (filterMethod) => [...controllers].filter(filterMethod),
        addUmbController: (controller) => void controllers.add(controller),
        removeUmbControllerByAlias: () => {},
        removeUmbController: (controller) => void controllers.delete(controller),
        getHostElement: () => document.createElement("div"),
    };
}

const flush = () => vi.advanceTimersByTimeAsync(0);

async function setup({ connected = true, shared = true, truncates = true } = {}) {
    const host = createFakeHost();
    let callbacks!: AgentClientCallbacks;
    let stored: any[] = [];
    const load = vi.fn(async () => stored);
    const hub = new FakeHub();
    const sendMessage = vi.fn();
    const truncate = vi.fn(async () => {});
    hub.connected.next(connected);
    hub.handlers.Watch = () => ({ activeRun: null, queue: [] });
    const queue = new UaiCollaborativeQueue(hub, {
        sendDetached: async () => ({ outcome: "sent" }),
        notify: () => {},
    });
    const controller: UaiRunController = new UaiRunController(host, new UaiHitlContext(host), {
        toolRendererManager: {} as never,
        conversationStrategy: {
            createClient: (_agent, cb) => {
                callbacks = cb;
                return { sendMessage, reset: vi.fn() } as unknown as UaiAgentClient;
            },
            loadInitial: load,
            outbound: (messages) => messages,
            onTruncate: truncates ? truncate : undefined,
        },
        interruptHandlers: [],
        onRunRefused: (error, message) =>
            uaiHandleRunRefused(error, message, {
                conversationId: "c",
                canQueue: hub.isConnected,
                queue,
                reload: () => void controller.reloadMessages(),
                checkAccess: () => {},
                notify: () => {},
            }),
    });
    controller.setAgent({ id: "a", name: "a", alias: "a" });
    const watch = new UaiCollaborativeWatch(
        hub,
        queue,
        {
            get isRunning() {
                return controller.isRunning;
            },
            isShared: shared,
            isLoaded: true,
            reload: () => controller.reloadMessages(),
            observeRun: (userName) => controller.observeRun({ userName }),
            refresh: async () => true,
            lostAccess: () => {},
        },
        () => "me",
    );
    const loaded = controller.loadInitialMessages();
    watch.open("c", null, loaded);
    await loaded;
    await flush();
    const fail = (status?: number) => callbacks.onError?.(Object.assign(new Error("boom"), { status }));
    return {
        controller,
        hub,
        watch,
        fail,
        truncate,
        load,
        sends: () => sendMessage.mock.calls.length,
        answer: (id: string, content: string) => {
            callbacks.onTextStart?.(id);
            callbacks.onTextDelta?.(content);
            callbacks.onRunFinished?.({ outcome: "success" });
        },
        sent: () => (sendMessage.mock.calls.at(-1)![0] as Array<{ content: string }>).map((m) => m.content),
        callbacks: () => callbacks,
        store: (messages: any[]) => (stored = messages),
        thread: () => controller.messages.map((m) => m.content),
    };
}

const row = (id: string, content: string) => ({ id, role: "user", content, timestamp: new Date() });

describe("Reloading a chat", () => {
    beforeEach(() => vi.useFakeTimers());
    afterEach(() => vi.useRealTimers());

    it.each([true, false])("keeps a failed first message and its error (shared: %s)", async (shared) => {
        const s = await setup({ shared });
        s.controller.sendUserMessage("hello");
        s.fail();
        await s.controller.reloadMessages();
        expect(s.thread()).toEqual(["hello", "Error: boom"]);
    });

    it("keeps a message refused while the hub was down, after it reconnects", async () => {
        const s = await setup({ connected: false });
        s.controller.sendUserMessage("my long text");
        s.fail(409);
        s.hub.connected.next(true);
        await flush();
        expect(s.thread()).toEqual(["my long text", "Error: boom"]);
    });

    it("keeps a failed message when someone else's run starts", async () => {
        const s = await setup();
        s.controller.sendUserMessage("my text");
        s.fail(500);
        s.store([row("o1", "theirs")]);
        s.hub.events.next({
            type: "runStarted",
            conversationId: "c",
            runId: "r",
            senderUserKey: "other",
            senderName: "P",
        });
        await flush();
        expect(s.thread()).toEqual(["theirs", "my text", "Error: boom"]);
    });

    it("shows the stored message once", async () => {
        const s = await setup();
        s.controller.sendUserMessage("hello");
        const id = s.controller.messages[0].id;
        s.fail(500);
        s.store([row(id, "hello")]);
        await s.controller.reloadMessages();
        expect(s.thread()).toEqual(["hello", "Error: boom"]);
    });

    it("drops the old failure once a later message was answered", async () => {
        const s = await setup();
        s.controller.sendUserMessage("first");
        s.fail(500);
        s.controller.sendUserMessage("second");
        s.callbacks().onRunFinished?.({ outcome: "success" });
        s.store([row("s2", "second")]);
        await s.controller.reloadMessages();
        expect(s.thread()).toEqual(["second"]);
    });

    it("keeps both messages when the next one fails too", async () => {
        const s = await setup();
        s.controller.sendUserMessage("first");
        s.fail(500);
        s.controller.sendUserMessage("second");
        s.fail(500);
        await s.controller.reloadMessages();
        expect(s.thread()).toEqual(["first", "Error: boom", "second", "Error: boom"]);
    });

    describe("regenerating asks the store what it holds", () => {
        beforeEach(() => vi.spyOn(console, "error").mockImplementation(() => {}));

        const failedSend = async (status?: number) => {
            const s = await setup();
            s.controller.sendUserMessage("mine");
            const id = s.controller.messages[0].id;
            s.fail(status);
            return { ...s, id };
        };

        it.each([403, 404, 409])("sends an unstored message as new after a %s", async (status) => {
            const s = await setup({ connected: false });
            s.controller.sendUserMessage("mine");
            s.fail(status);
            await s.controller.regenerateLastMessage();
            expect([s.truncate.mock.calls.length, s.sent()]).toEqual([0, ["mine"]]);
        });

        it.each([500, undefined])("sends an unstored message as new after a %s", async (status) => {
            const s = await failedSend(status);
            await s.controller.regenerateLastMessage();
            expect([s.truncate.mock.calls.length, s.sent()]).toEqual([0, ["mine"]]);
        });

        it("sends it as new again when the retry fails too", async () => {
            const s = await failedSend(403);
            await s.controller.regenerateLastMessage();
            s.fail(500);
            await s.controller.regenerateLastMessage();
            expect([s.truncate.mock.calls.length, s.sends(), s.sent()]).toEqual([0, 3, ["mine"]]);
        });

        it("keeps a colleague's reply when your send below it never got through", async () => {
            const s = await setup();
            s.store([row("o1", "theirs"), { ...row("a1", "their reply"), role: "assistant" }]);
            await s.controller.reloadMessages();
            s.controller.sendUserMessage("mine");
            s.fail();
            await s.controller.regenerateLastMessage();
            expect([s.truncate.mock.calls.length, s.sent()]).toEqual([0, ["theirs", "their reply", "mine"]]);
        });

        it("truncates a failed message the store does have", async () => {
            const s = await failedSend(500);
            s.store([row(s.id, "mine")]);
            await s.controller.regenerateLastMessage();
            expect([s.truncate.mock.calls.length, s.sends()]).toEqual([1, 2]);
        });

        it("stops when a colleague has sent since, and shows what they sent", async () => {
            const s = await setup();
            s.controller.sendUserMessage("mine");
            const id = s.controller.messages[0].id;
            s.answer("a1", "my reply");
            s.store([row(id, "mine"), row("o1", "theirs"), { ...row("a2", "their reply"), role: "assistant" }]);
            await s.controller.regenerateLastMessage();
            expect([s.truncate.mock.calls.length, s.sends(), s.thread()]).toEqual([
                0,
                1,
                ["mine", "theirs", "their reply"],
            ]);
        });

        it("leaves the thread when the store can't be read", async () => {
            const s = await failedSend(500);
            s.load.mockRejectedValueOnce(new Error("offline"));
            await s.controller.regenerateLastMessage();
            expect([s.truncate.mock.calls.length, s.sends(), s.thread()]).toEqual([0, 1, ["mine", "Error: boom"]]);
        });

        it("answers two quick clicks once", async () => {
            const s = await failedSend(500);
            await Promise.all([s.controller.regenerateLastMessage(), s.controller.regenerateLastMessage()]);
            expect([s.truncate.mock.calls.length, s.sends()]).toEqual([0, 2]);
        });

        it("gives way to a message sent while it reads the store", async () => {
            const s = await failedSend(500);
            const regenerating = s.controller.regenerateLastMessage();
            s.controller.sendUserMessage("next");
            await regenerating;
            expect([s.truncate.mock.calls.length, s.sends()]).toEqual([0, 2]);
        });

        it.each([
            [
                "an approval is answered",
                (c: UaiRunController) => c.respondToApprovals([{ toolCallId: "t", approved: true }]),
            ],
            ["someone else's run is shown", (c: UaiRunController) => void c.observeRun({ userName: "P" })],
        ])("gives way when %s while it reads the store", async (_, act) => {
            const s = await failedSend(500);
            s.store([row(s.id, "mine")]);
            const regenerating = s.controller.regenerateLastMessage();
            act(s.controller);
            await regenerating;
            expect(s.truncate).not.toHaveBeenCalled();
        });

        it("does nothing when the chat is left while it reads the store", async () => {
            const s = await failedSend(500);
            const regenerating = s.controller.regenerateLastMessage();
            s.controller.abortRun();
            await regenerating;
            expect([s.truncate.mock.calls.length, s.sends()]).toEqual([0, 1]);
        });

        it("never reads the store for a strategy that doesn't truncate", async () => {
            const s = await setup({ truncates: false });
            s.controller.sendUserMessage("mine");
            s.fail(500);
            const reads = s.load.mock.calls.length;
            await s.controller.regenerateLastMessage();
            expect([s.load.mock.calls.length - reads, s.sends()]).toEqual([0, 2]);
        });
    });

    it("keeps a cancelled message the store doesn't have", async () => {
        const s = await setup();
        s.controller.sendUserMessage("mine");
        s.controller.abortRun();
        await s.controller.reloadMessages();
        expect(s.thread()).toEqual(["mine"]);
    });

    it("doesn't move an old failure below a colleague's later turn", async () => {
        const s = await setup();
        s.controller.sendUserMessage("mine");
        const id = s.controller.messages[0].id;
        s.fail(500);
        s.store([row(id, "mine"), row("o1", "theirs"), { ...row("a1", "their reply"), role: "assistant" }]);
        await s.controller.reloadMessages();
        expect(s.thread()).toEqual(["mine", "theirs", "their reply"]);
    });

    it("keeps a guardrail-blocked question and its notice", async () => {
        const s = await setup();
        s.controller.sendUserMessage("blocked question");
        s.callbacks().onError?.(new Error("Blocked"), "GuardrailBlocked");
        await s.controller.reloadMessages();
        expect(s.thread()).toEqual(["blocked question", "Error: Blocked"]);
    });
});

describe("A reload and what is on screen", () => {
    beforeEach(() => vi.useFakeTimers());
    afterEach(() => vi.useRealTimers());

    const image = { type: "image", source: { type: "data", value: "aGk=", mimeType: "image/png" } };

    it("keeps the attachments of a message, under the stored text", async () => {
        const s = await setup();
        s.controller.sendUserMessage("look", [], [{ type: "text", text: "look" }, image as never]);
        const id = s.controller.messages[0].id;
        s.answer("a1", "seen");
        s.store([row(id, "look (redacted)"), { id: "a1", role: "assistant", content: "seen", timestamp: new Date() }]);
        await s.controller.reloadMessages();
        expect(s.controller.messages[0].contentParts).toEqual([{ type: "text", text: "look (redacted)" }, image]);
    });

    describe("another member's message, shown while their reply streams", () => {
        const theirs = async () => {
            const s = await setup();
            const run = { conversationId: "c", runId: "r", senderUserKey: "sam", senderName: "Sam" };
            s.hub.events.next({ type: "runStarted", ...run });
            await flush();
            s.hub.events.next({ type: "userMessage", ...run, messageId: "u1", text: "hi", attachmentNames: [] });
            return s;
        };
        const finish = async (s: Awaited<ReturnType<typeof theirs>>, failed: boolean) => {
            s.hub.events.next({ type: "runFinished", conversationId: "c", runId: "r", failed });
            await flush();
        };

        it("is shown as theirs", async () => {
            const s = await theirs();
            expect(s.controller.messages.map((m) => [m.id, m.content, m.sender?.name])).toEqual([["u1", "hi", "Sam"]]);
        });

        it("is shown once when told twice", async () => {
            const s = await theirs();
            const run = { conversationId: "c", runId: "r", senderUserKey: "sam", senderName: "Sam" };
            s.hub.events.next({ type: "userMessage", ...run, messageId: "u1", text: "hi", attachmentNames: [] });
            expect(s.thread()).toEqual(["hi"]);
        });

        it("stays through a reload while the reply runs", async () => {
            const s = await theirs();
            await s.controller.reloadMessages();
            expect(s.thread()).toEqual(["hi"]);
        });

        it("is replaced by the stored message, not doubled", async () => {
            const s = await theirs();
            s.store([row("u1", "hi (saved)")]);
            await finish(s, false);
            expect(s.thread()).toEqual(["hi (saved)"]);
        });

        it("goes when the reply fails and nothing was saved", async () => {
            const s = await theirs();
            await finish(s, true);
            expect(s.thread()).toEqual([]);
        });
    });
});
