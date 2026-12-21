import { describe, expect, it, vi } from "vitest";
import type { UmbController, UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { AgentClientCallbacks, UaiAgentClient } from "@umbraco-ai/agent";
import { UaiRunController } from "./run.controller.js";
import { UaiHitlContext } from "./hitl.context.js";
import type { UaiConversationStrategy } from "./conversation-strategy.js";
import type { UaiToolRendererManager } from "./tool-renderer.manager.js";
import type { UaiInterruptInfo } from "../types/index.js";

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

const approval = (callId: string): UaiInterruptInfo => ({
    id: `approval:${callId}`,
    reason: "human_approval",
    type: "approval",
    title: "",
    message: "",
    payload: { toolCallId: callId },
});

/** Wires a real run controller to a real UaiHitlContext, with a stand-in for the approval handler. */
function createHarness() {
    const host = createFakeHost();
    const hitl = new UaiHitlContext(host);
    const sendMessage = vi.fn();
    let callbacks!: AgentClientCallbacks;
    const strategy: UaiConversationStrategy = {
        createClient: (_agent, cb) => {
            callbacks = cb;
            return { sendMessage, reset: vi.fn() } as unknown as UaiAgentClient;
        },
        loadInitial: async () => [],
        outbound: (messages) => messages,
    };
    const handled: string[] = [];
    const controller = new UaiRunController(host, hitl, {
        toolRendererManager: {} as UaiToolRendererManager,
        conversationStrategy: strategy,
        interruptHandlers: [
            {
                reason: "human_approval",
                handle: (interrupt, context) => {
                    handled.push(interrupt.id);
                    hitl.setInterrupt(interrupt, context);
                },
            },
            { reason: "tool_call", handle: () => {} },
        ],
    });
    controller.setAgent({ id: "agent-1", name: "Agent", alias: "agent" });

    const cards: Array<UaiInterruptInfo | undefined> = [];
    hitl.interrupt$.subscribe((card) => cards.push(card));

    return {
        controller,
        hitl,
        handled,
        sendMessage,
        callbacks: () => callbacks,
        currentCard: () => cards[cards.length - 1],
        finishWith: (...interrupts: UaiInterruptInfo[]) =>
            callbacks.onRunFinished?.({ outcome: "interrupt", interrupt: interrupts[0], interrupts }),
        startToolCalls: (...ids: string[]) =>
            ids.forEach((id) => callbacks.onToolCallStart?.({ id, name: "publish", arguments: "", status: "pending" })),
    };
}

const approve = JSON.stringify({ approved: true });
const deny = JSON.stringify({ approved: false });

describe("Several approvals at once", () => {
    it("shows the cards one at a time, in order", () => {
        const h = createHarness();
        h.controller.sendUserMessage("publish four pages");

        h.finishWith(approval("a"), approval("b"), approval("c"));
        expect(h.currentCard()?.id).toBe("approval:a");

        h.hitl.respond(approve);
        expect(h.currentCard()?.id).toBe("approval:b");

        h.hitl.respond(approve);
        expect(h.currentCard()?.id).toBe("approval:c");
    });

    it("resumes once, with one entry per approval, only after the last answer", () => {
        const h = createHarness();
        h.controller.sendUserMessage("publish");
        h.finishWith(approval("a"), approval("b"), approval("c"));

        h.hitl.respond(approve);
        h.hitl.respond(approve);
        expect(h.sendMessage).toHaveBeenCalledTimes(1);

        h.hitl.respond(approve);
        expect(h.sendMessage).toHaveBeenCalledTimes(2);
        expect(h.sendMessage.mock.calls[1][3]).toEqual([
            { interruptId: "approval:a", status: "resolved", payload: { approved: true } },
            { interruptId: "approval:b", status: "resolved", payload: { approved: true } },
            { interruptId: "approval:c", status: "resolved", payload: { approved: true } },
        ]);
        expect(h.currentCard()).toBeUndefined();
    });

    it("marks only the denied call as errored", () => {
        const h = createHarness();
        h.controller.sendUserMessage("publish");
        h.startToolCalls("a", "b");
        h.finishWith(approval("a"), approval("b"));

        h.hitl.respond(approve);
        h.hitl.respond(deny);

        const resume = h.sendMessage.mock.calls[1][3] as Array<{ payload: { approved: boolean } }>;
        expect(resume.map((entry) => entry.payload.approved)).toEqual([true, false]);
        const calls = h.controller.messages.flatMap((m) => m.toolCalls ?? []);
        expect(calls.find((c) => c.id === "a")?.status).not.toBe("error");
        expect(calls.find((c) => c.id === "b")?.status).toBe("error");
    });

    it("drops the queue when a new turn starts, so a late answer sends nothing", () => {
        const h = createHarness();
        h.controller.sendUserMessage("publish");
        h.finishWith(approval("a"), approval("b"));

        h.controller.sendUserMessage("never mind"); // sends once more
        const sent = h.sendMessage.mock.calls.length;
        h.hitl.respond(approve);
        h.hitl.respond(approve);

        expect(h.sendMessage).toHaveBeenCalledTimes(sent);
    });

    it("clears the card and the queue when the turn is cancelled", () => {
        const h = createHarness();
        h.controller.sendUserMessage("publish");
        h.finishWith(approval("a"), approval("b"));
        // The run reports activity while the card is up, so Cancel counts as cancelling a run in flight.
        h.startToolCalls("late");
        h.controller.abortRun();
        h.hitl.respond(approve);

        expect(h.currentCard()).toBeUndefined();
        expect(h.handled).toEqual(["approval:a"]);
        expect(h.sendMessage).toHaveBeenCalledTimes(1);
    });
});

describe("A single approval", () => {
    it("shows one card and resumes with one entry, as before", () => {
        const h = createHarness();
        h.controller.sendUserMessage("publish");
        h.finishWith(approval("a"));

        expect(h.currentCard()?.id).toBe("approval:a");
        h.hitl.respond(approve);

        expect(h.sendMessage).toHaveBeenCalledTimes(2);
        expect(h.sendMessage.mock.calls[1][3]).toEqual([
            { interruptId: "approval:a", status: "resolved", payload: { approved: true } },
        ]);
    });

    it("still works when the client only sent the first interrupt", () => {
        const h = createHarness();
        h.controller.sendUserMessage("publish");
        h.callbacks().onRunFinished?.({ outcome: "interrupt", interrupt: approval("a") });

        h.hitl.respond(approve);

        expect(h.sendMessage.mock.calls[1][3]).toHaveLength(1);
    });
});

describe("Mixed interrupt reasons", () => {
    it("keeps the single-interrupt flow, handling only the first", () => {
        const h = createHarness();
        h.controller.sendUserMessage("do things");
        const frontendTool: UaiInterruptInfo = {
            id: "t1",
            reason: "tool_call",
            type: "custom",
            title: "",
            message: "",
        };

        h.finishWith(approval("a"), frontendTool);
        h.hitl.respond(approve);

        expect(h.sendMessage.mock.calls[1][3]).toHaveLength(1);
        expect(h.currentCard()).toBeUndefined();
    });
});
