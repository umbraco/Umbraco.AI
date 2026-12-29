import { describe, expect, it, vi } from "vitest";
import type { UmbController, UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { AgentClientCallbacks, UaiAgentClient, UaiChatMessage } from "@umbraco-ai/agent";
import { UaiRunController } from "./run.controller.js";
import { UaiHitlContext } from "./hitl.context.js";
import type { UaiConversationStrategy } from "./conversation-strategy.js";
import type { UaiToolRendererManager } from "./tool-renderer.manager.js";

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

/** A server-persisted surface (sends only what isn't stored yet) or a client-owned one (sends everything). */
async function createHarness(persisted: boolean) {
    const host = createFakeHost();
    const sendMessage = vi.fn();
    let callbacks!: AgentClientCallbacks;
    let boundary = 0;
    const strategy: UaiConversationStrategy = {
        createClient: (_agent, cb) => {
            callbacks = cb;
            return { sendMessage, reset: vi.fn() } as unknown as UaiAgentClient;
        },
        loadInitial: async () => {
            boundary = persisted ? history.length : 0;
            return history;
        },
        outbound: (messages) => messages.slice(boundary),
        onServerPersistedBoundary: (id, messages) => {
            // Only ever forwards, as the Workspace strategy does.
            if (persisted) boundary = Math.max(boundary, messages.findIndex((m) => m.id === id) + 1);
        },
    };
    const controller = new UaiRunController(host, new UaiHitlContext(host), {
        toolRendererManager: {} as UaiToolRendererManager,
        conversationStrategy: strategy,
        interruptHandlers: [{ reason: "tool_call", handle: (_i, context) => context.resume() }],
    });
    controller.setAgent({ id: "agent-1", name: "Agent", alias: "agent" });
    await controller.loadInitialMessages();

    const sent = () => sendMessage.mock.calls.at(-1)![0] as UaiChatMessage[];
    /** What the server echoes after storing an attached file: only what it was sent, the file by reference. */
    const snapshot = () =>
        callbacks.onMessagesSnapshot!(
            sent().map((m) => ({ ...m, contentParts: m.contentParts && [{ type: "text", text: "by reference" }] })),
        );
    return { controller, sendMessage, sent, snapshot, callbacks: () => callbacks };
}

const file = [{ type: "text" as const, text: "see file" }];

describe("A messages snapshot after sending a file", () => {
    it("keeps the earlier messages of a saved chat", async () => {
        const h = await createHarness(true);
        h.controller.sendUserMessage("see file", [], file);

        h.snapshot();

        expect(h.controller.messages.map((m) => m.content)).toEqual(["first", "answer", "see file"]);
    });

    it("still adopts the file reference on the message that was sent", async () => {
        const h = await createHarness(true);
        h.controller.sendUserMessage("see file", [], file);

        h.snapshot();

        expect(h.controller.messages.at(-1)!.contentParts).toEqual([{ type: "text", text: "by reference" }]);
    });

    it("still sends the tool result after a frontend tool in that turn", async () => {
        const h = await createHarness(true);
        h.controller.sendUserMessage("see file", [], file);
        h.snapshot();
        h.callbacks().onCustomEvent!("conversation_persisted_boundary", {
            lastPersistedMessageId: h.controller.messages.at(-1)!.id,
        });
        h.callbacks().onToolCallStart!({ id: "c1", name: "set_value", arguments: "", status: "pending" });
        h.callbacks().onToolCallResult!("c1", "done");
        h.callbacks().onRunFinished!({
            outcome: "interrupt",
            interrupt: { id: "i", reason: "tool_call", type: "custom", title: "", message: "" },
        });

        await vi.waitFor(() => expect(h.sendMessage).toHaveBeenCalledTimes(2));

        expect(h.sent().map((m) => m.role)).toEqual(["assistant", "tool"]);
    });

    it("replaces nothing for a surface that sends its whole history", async () => {
        const h = await createHarness(false);
        h.controller.sendUserMessage("see file", [], file);

        h.snapshot();

        expect(h.controller.messages.map((m) => m.content)).toEqual(["first", "answer", "see file"]);
    });
});

describe.each([
    ["a saved chat", true],
    ["a surface that sends its whole history", false],
])("A messages snapshot after a blocked turn in %s", (_name, persisted) => {
    it("keeps the blocked turn where it was", async () => {
        const h = await createHarness(persisted);
        h.controller.sendUserMessage("blocked question");
        h.callbacks().onError!(new Error("Blocked"), "GuardrailBlocked");
        h.controller.sendUserMessage("see file", [], file);

        h.snapshot();

        expect(h.controller.messages.map((m) => m.content)).toEqual([
            "first",
            "answer",
            "blocked question",
            "Error: Blocked",
            "see file",
        ]);
    });
});
