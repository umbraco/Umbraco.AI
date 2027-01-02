import { describe, expect, it, vi } from "vitest";
import type { UmbController, UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { AgentClientCallbacks, UaiAgentClient } from "@umbraco-ai/agent";
import { UaiRunController, type UaiRunControllerConfig } from "./run.controller.js";
import { UaiHitlContext } from "./hitl.context.js";
import type { UaiConversationStrategy } from "./conversation-strategy.js";
import type { UaiToolRendererManager } from "./tool-renderer.manager.js";
import type { UaiChatMessage, UaiInterruptInfo, UaiObservedReply } from "../types/index.js";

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

const at = new Date();
const history: UaiChatMessage[] = [
    { id: "u1", role: "user", content: "first", timestamp: at },
    { id: "a1", role: "assistant", content: "answer", timestamp: at },
];

async function createHarness(config: Partial<UaiRunControllerConfig> = {}) {
    const host = createFakeHost();
    const hitl = new UaiHitlContext(host);
    const sendMessage = vi.fn();
    let callbacks!: AgentClientCallbacks;
    let stored: UaiChatMessage[] = history;
    let boundary = 0;
    const strategy: UaiConversationStrategy = {
        createClient: (_agent, cb) => {
            callbacks = cb;
            return { sendMessage, reset: vi.fn() } as unknown as UaiAgentClient;
        },
        loadInitial: async () => {
            boundary = stored.length;
            return stored;
        },
        outbound: (messages) => messages.slice(boundary),
        onTurnComplete: (messages) => (boundary = messages.length),
    };
    const frontendHandler = vi.fn();
    const controller = new UaiRunController(host, hitl, {
        toolRendererManager: {} as UaiToolRendererManager,
        conversationStrategy: strategy,
        interruptHandlers: [
            { reason: "tool_call", handle: frontendHandler },
            { reason: "human_approval", handle: (i, context) => hitl.setInterrupt(i, context) },
        ],
        ...config,
    });
    controller.setAgent({ id: "agent-1", name: "Agent", alias: "agent" });
    await controller.loadInitialMessages();

    let reply: UaiObservedReply | undefined;
    controller.observedReply$.subscribe((value) => (reply = value));
    let running = false;
    controller.isRunning$.subscribe((value) => (running = value));
    let card: UaiInterruptInfo | undefined;
    hitl.interrupt$.subscribe((value) => (card = value));

    return {
        controller,
        hitl,
        strategy,
        sendMessage,
        frontendHandler,
        callbacks: () => callbacks,
        store: (messages: UaiChatMessage[]) => (stored = messages),
        reply: () => reply,
        running: () => running,
        card: () => card,
        contents: () => controller.messages.map((m) => m.content),
        sent: () => sendMessage.mock.calls.at(-1)![0] as UaiChatMessage[],
    };
}

const text = (delta: string) => [
    { type: "RUN_STARTED", threadId: "t", runId: "r" },
    { type: "TEXT_MESSAGE_START", messageId: "m1", role: "assistant" },
    { type: "TEXT_MESSAGE_CONTENT", messageId: "m1", delta },
];

const toolCall = [
    { type: "TOOL_CALL_START", toolCallId: "c1", toolCallName: "publish" },
    { type: "TOOL_CALL_ARGS", toolCallId: "c1", delta: '{"id":1}' },
    { type: "TOOL_CALL_END", toolCallId: "c1" },
];

describe("observeRun", () => {
    it("shows the other person's reply as it streams", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;

        text("Hello").forEach((event) => run.apply(event));

        expect(h.contents()).toEqual(["first", "answer", "Hello"]);
    });

    it("says whose reply is streaming", async () => {
        const h = await createHarness();

        h.controller.observeRun({ userName: "Priya" });

        expect(h.reply()).toEqual({ userName: "Priya", isStreaming: true });
    });

    it("does not count as a run of this user", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;

        [...text("Hello"), ...toolCall].forEach((event) => run.apply(event));

        expect(h.running()).toBe(false);
    });

    it("shows tool calls with their arguments and result", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;

        [...toolCall, { type: "TOOL_CALL_RESULT", toolCallId: "c1", content: "ok" }].forEach((e) => run.apply(e));

        expect(h.controller.messages.flatMap((m) => m.toolCalls ?? [])).toMatchObject([
            { id: "c1", arguments: '{"id":1}', result: "ok", status: "completed" },
        ]);
    });

    it("never runs a frontend tool or raises a prompt", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;

        [
            ...toolCall,
            {
                type: "RUN_FINISHED",
                threadId: "t",
                runId: "r",
                outcome: { type: "interrupt", interrupts: [{ id: "i", reason: "tool_call" }] },
            },
        ].forEach((e) => run.apply(e));

        expect(h.frontendHandler).not.toHaveBeenCalled();
    });

    it("never sends anything", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;

        text("Hello").forEach((event) => run.apply(event));
        run.end();

        expect(h.sendMessage).not.toHaveBeenCalled();
    });

    it("marks a call as waiting for the person who asked", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;

        [
            ...toolCall,
            { type: "CUSTOM", name: "approval_waiting", value: { toolCallId: "c1", userName: "Priya Shah" } },
        ].forEach((e) => run.apply(e));

        expect(h.controller.messages.at(-1)!.toolApprovals).toEqual([
            { toolCallId: "c1", status: "Waiting", userName: "Priya Shah", isCurrentUser: false },
        ]);
    });

    it("drops the streamed reply when the run errors", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;

        [...text("Hello"), { type: "RUN_ERROR", message: "This reply failed." }].forEach((e) => run.apply(e));

        expect(h.contents()).toEqual(["first", "answer"]);
    });

    it("drops the streamed reply when the run ends as failed", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;
        text("Hello").forEach((event) => run.apply(event));

        run.end({ failed: true });

        expect(h.contents()).toEqual(["first", "answer"]);
    });

    it("clears the reply indicator when the run ends", async () => {
        const h = await createHarness();

        h.controller.observeRun({ userName: "Priya" })!.end();

        expect(h.reply()).toBeUndefined();
    });

    it("says the reply is running, not streaming, after a gap", async () => {
        const h = await createHarness();

        h.controller.observeRun({ userName: "Priya" })!.gap();

        expect(h.reply()).toEqual({ userName: "Priya", isStreaming: false });
    });

    it("applies nothing after a gap", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;

        run.gap();
        text("Hello").forEach((event) => run.apply(event));

        expect(h.contents()).toEqual(["first", "answer"]);
    });

    it("is refused while this user's own run is in flight", async () => {
        const h = await createHarness();
        h.controller.sendUserMessage("mine");

        expect(h.controller.observeRun({ userName: "Priya" })).toBeUndefined();
    });

    it("stops when this user starts a run", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;

        h.controller.sendUserMessage("mine");
        text("Hello").forEach((event) => run.apply(event));

        expect(h.contents()).toEqual(["first", "answer", "mine"]);
    });
});

describe("reloadMessages", () => {
    const saved: UaiChatMessage[] = [
        ...history,
        { id: "s-u2", role: "user", content: "theirs", timestamp: at },
        { id: "s-a2", role: "assistant", content: "Hello there", timestamp: at },
    ];

    it("replaces the streamed reply of a finished run with the saved messages", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;
        text("Hello").forEach((event) => run.apply(event));
        run.end();
        h.store(saved);

        await h.controller.reloadMessages();

        expect(h.contents()).toEqual(["first", "answer", "theirs", "Hello there"]);
    });

    it("keeps a reply that is still streaming after the saved messages", async () => {
        const h = await createHarness();
        const run = h.controller.observeRun({ userName: "Priya" })!;
        text("Hel").forEach((event) => run.apply(event));
        h.store(saved.slice(0, 3));

        await h.controller.reloadMessages();
        run.apply({ type: "TEXT_MESSAGE_CONTENT", messageId: "m1", delta: "lo" });

        expect(h.contents()).toEqual(["first", "answer", "theirs", "Hello"]);
    });

    it("leaves the thread alone while this user's own run is in flight", async () => {
        const h = await createHarness();
        h.controller.sendUserMessage("mine");

        await h.controller.reloadMessages();

        expect(h.contents()).toEqual(["first", "answer", "mine"]);
    });

    it("keeps a message sent while it was loading", async () => {
        const h = await createHarness();
        h.store(saved);

        const reload = h.controller.reloadMessages();
        h.controller.sendUserMessage("mine");
        await reload;

        expect(h.contents().at(-1)).toBe("mine");
    });

    const waiting = (status: "Waiting" | "Cancelled"): UaiChatMessage => ({
        id: "s-a3",
        role: "assistant",
        content: "",
        timestamp: at,
        toolCalls: [{ id: "c1", name: "publish", arguments: "{}", status: "pending" }],
        toolApprovals: [{ toolCallId: "c1", status, isCurrentUser: true }],
    });

    async function withCard() {
        const h = await createHarness();
        h.controller.sendUserMessage("publish");
        h.callbacks().onToolCallStart!({ id: "c1", name: "publish", arguments: "", status: "pending" });
        const interrupt: UaiInterruptInfo = {
            id: "approval:c1",
            reason: "human_approval",
            type: "approval",
            title: "",
            message: "",
            payload: { toolCallId: "c1" },
        };
        h.callbacks().onRunFinished!({ outcome: "interrupt", interrupt, interrupts: [interrupt] });
        return h;
    }

    it("keeps this user's approval card while the request still waits", async () => {
        const h = await withCard();
        h.store([...history, waiting("Waiting")]);

        await h.controller.reloadMessages();

        expect(h.card()?.id).toBe("approval:c1");
    });

    it("closes this user's approval card once the request is cancelled", async () => {
        const h = await withCard();
        h.store([...history, waiting("Cancelled")]);

        await h.controller.reloadMessages();

        expect(h.card()).toBeUndefined();
    });

    const truncatable = async () => {
        const h = await withCard();
        h.strategy.onTruncate = async () => {};
        return h;
    };

    it("closes this user's approval card once a stored thread no longer has the request", async () => {
        const h = await truncatable();

        await h.controller.reloadMessages();

        expect(h.card()).toBeUndefined();
    });

    it.each([
        ["doesn't have the request", []],
        ["only has an older one with the same id", [waiting("Cancelled")]],
    ])("keeps the approval card when a partial read %s", async (_, read) => {
        const h = await truncatable();
        h.strategy.isPartial = () => true;
        h.store([...history, ...read]);

        await h.controller.reloadMessages();

        expect(h.card()?.id).toBe("approval:c1");
    });

    it("closes this user's approval card when its reply is regenerated", async () => {
        const h = await truncatable();
        h.store([{ ...history[0] }, waiting("Waiting")]);
        await h.controller.reloadMessages();
        const lastUser = h.controller.messages.filter((msg) => msg.role === "user").at(-1)!;
        h.store([lastUser, waiting("Waiting")]);

        await h.controller.regenerateLastMessage();

        expect(h.card()).toBeUndefined();
    });

    it("keeps the approval card when the reply can't be removed to regenerate it", async () => {
        const h = await truncatable();
        h.strategy.onTruncate = () => Promise.reject(new Error("down"));
        h.store([history[0], waiting("Waiting")]);
        await h.controller.reloadMessages();
        const lastUser = h.controller.messages.filter((msg) => msg.role === "user").at(-1)!;
        h.store([lastUser, waiting("Waiting")]);

        await h.controller.regenerateLastMessage();

        expect(h.card()?.id).toBe("approval:c1");
    });

    it("names every request the reply asked for while a card is up", async () => {
        const h = await createHarness();
        h.controller.sendUserMessage("publish");
        const asks = ["c1", "c2"].map(
            (id): UaiInterruptInfo => ({
                id: `approval:${id}`,
                reason: "human_approval",
                type: "approval",
                title: "",
                message: "",
                payload: { toolCallId: id },
            }),
        );
        h.callbacks().onRunFinished!({ outcome: "interrupt", interrupt: asks[0], interrupts: asks });
        const whileUp = h.controller.openApprovalCallIds;

        h.controller.sendUserMessage("never mind");

        expect([whileUp, h.controller.openApprovalCallIds]).toEqual([["c1", "c2"], []]);
    });

    it("closes this user's approval card when they send a new message instead", async () => {
        const h = await withCard();

        h.controller.sendUserMessage("never mind");

        expect(h.card()).toBeUndefined();
    });
});

describe("respondToApprovals", () => {
    const restored: UaiChatMessage[] = [
        ...history,
        {
            id: "s-a3",
            role: "assistant",
            content: "",
            timestamp: at,
            toolCalls: [{ id: "c1", name: "publish", arguments: "{}", status: "pending" }],
            toolApprovals: [{ toolCallId: "c1", status: "Waiting", isCurrentUser: true }],
        },
    ];

    async function answer(approved: boolean) {
        const h = await createHarness();
        h.store(restored);
        await h.controller.reloadMessages();
        h.controller.respondToApprovals([{ toolCallId: "c1", approved }]);
        await vi.waitFor(() => expect(h.sendMessage).toHaveBeenCalled());
        return h;
    }

    it("resumes the saved request with the answer", async () => {
        const h = await answer(true);

        expect(h.sendMessage.mock.calls[0][3]).toEqual([
            { interruptId: "approval:c1", status: "resolved", payload: { approved: true } },
        ]);
    });

    it("stops showing the request as waiting", async () => {
        const h = await answer(true);

        expect(h.controller.messages.find((m) => m.id === "s-a3")!.toolApprovals![0].status).toBe("Approved");
    });

    it("marks a denied call as denied", async () => {
        const h = await answer(false);

        expect(h.controller.messages.find((m) => m.id === "s-a3")!.toolApprovals![0].status).toBe("Denied");
    });
});

describe("Answering an approval", () => {
    const waiting: UaiChatMessage = {
        id: "s-a3",
        role: "assistant",
        content: "",
        timestamp: at,
        toolCalls: [{ id: "c1", name: "publish", arguments: "{}", status: "pending" }],
        toolApprovals: [{ toolCallId: "c1", status: "Waiting", isCurrentUser: true }],
    };
    const saved = (h: Awaited<ReturnType<typeof createHarness>>) => h.controller.messages.find((m) => m.id === "s-a3")!;

    /** A live card left open across a reload, which gives its message the saved request. */
    async function liveCardAfterReload(config: Partial<UaiRunControllerConfig> = {}) {
        const h = await createHarness(config);
        h.controller.sendUserMessage("publish");
        h.callbacks().onToolCallStart!({ id: "c1", name: "publish", arguments: "", status: "pending" });
        const interrupt: UaiInterruptInfo = {
            id: "approval:c1",
            reason: "human_approval",
            type: "approval",
            title: "",
            message: "",
            payload: { toolCallId: "c1" },
        };
        h.callbacks().onRunFinished!({ outcome: "interrupt", interrupt, interrupts: [interrupt] });
        h.store([...history, waiting]);
        await h.controller.reloadMessages();
        return h;
    }

    it("stops showing a request answered on the live card as waiting", async () => {
        const h = await liveCardAfterReload();

        h.hitl.respond(JSON.stringify({ approved: true }));

        expect(saved(h).toolApprovals![0].status).toBe("Approved");
    });

    async function refused(approved: boolean, onRunRefused: UaiRunControllerConfig["onRunRefused"] = () => true) {
        const h = await createHarness({ onRunRefused });
        h.store([...history, waiting]);
        await h.controller.reloadMessages();
        h.controller.respondToApprovals([{ toolCallId: "c1", approved }]);
        h.callbacks().onError!(Object.assign(new Error("A reply is running."), { status: 409 }));
        return h;
    }

    it("is waiting again when the answer is refused", async () => {
        const h = await refused(true);

        expect(saved(h).toolApprovals![0].status).toBe("Waiting");
    });

    it("puts a denied call back when the answer is refused", async () => {
        const h = await refused(false);

        expect(saved(h).toolCalls![0].status).toBe("pending");
    });

    it("hands the surface no message for a refused answer", async () => {
        const onRunRefused = vi.fn().mockReturnValue(true);

        await refused(true, onRunRefused);

        expect(onRunRefused).toHaveBeenCalledWith(expect.any(Error), undefined);
    });

    it("keeps the answer when nobody takes the refusal", async () => {
        const h = await refused(true, () => false);

        expect(saved(h).toolApprovals![0].status).toBe("Approved");
    });

    it("is waiting again when the live card's answer is refused", async () => {
        const h = await liveCardAfterReload({ onRunRefused: () => true });

        h.hitl.respond(JSON.stringify({ approved: true }));
        h.callbacks().onError!(new Error("refused"));

        expect(saved(h).toolApprovals![0].status).toBe("Waiting");
    });

    it("can be followed from inside the refusal", async () => {
        let followed: unknown;
        const h: Awaited<ReturnType<typeof createHarness>> = await createHarness({
            onRunRefused: () => (followed = h.controller.observeRun({ userName: "Priya" })) !== undefined,
        });
        h.controller.sendUserMessage("mine");

        h.callbacks().onError!(new Error("refused"));

        expect(followed).toBeDefined();
    });
});

describe("loadInitialMessages", () => {
    it("does not overwrite a newer reload when it finishes last", async () => {
        let finishSlow!: (messages: UaiChatMessage[]) => void;
        const loads = [new Promise<UaiChatMessage[]>((resolve) => (finishSlow = resolve)), Promise.resolve(history)];
        const controller = new UaiRunController(createFakeHost(), new UaiHitlContext(createFakeHost()), {
            toolRendererManager: {} as UaiToolRendererManager,
            conversationStrategy: {
                createClient: () => ({}) as UaiAgentClient,
                loadInitial: () => loads.shift()!,
                outbound: (messages) => messages,
            },
            interruptHandlers: [],
        });

        const first = controller.loadInitialMessages();
        await controller.reloadMessages();
        finishSlow([]);
        await first;

        expect(controller.messages).toEqual(history);
    });
});

describe("Sending", () => {
    it("uses the message id it is given", async () => {
        const h = await createHarness();

        h.controller.sendUserMessage("queued one", [], undefined, "queue-1");

        expect(h.sent()[0].id).toBe("queue-1");
    });

    const refusal = Object.assign(new Error("A reply is running."), { status: 409 });

    it("hands a refused message back", async () => {
        const onRunRefused = vi.fn().mockReturnValue(true);
        const h = await createHarness({ onRunRefused });
        h.controller.sendUserMessage("mine", [], undefined, "queue-1");

        h.callbacks().onError!(refusal);

        expect(onRunRefused).toHaveBeenCalledWith(refusal, expect.objectContaining({ id: "queue-1" }));
    });

    it("takes a refused message out of the thread without an error", async () => {
        const h = await createHarness({ onRunRefused: () => true });
        h.controller.sendUserMessage("mine");

        h.callbacks().onError!(refusal);

        expect(h.contents()).toEqual(["first", "answer"]);
    });

    it("is idle again after a refusal", async () => {
        const h = await createHarness({ onRunRefused: () => true });
        h.controller.sendUserMessage("mine");

        h.callbacks().onError!(refusal);

        expect(h.running()).toBe(false);
    });

    it("shows the error when nobody takes the refusal", async () => {
        const h = await createHarness({ onRunRefused: () => false });
        h.controller.sendUserMessage("mine");

        h.callbacks().onError!(refusal);

        expect(h.contents().at(-1)).toBe("Error: A reply is running.");
    });
});
