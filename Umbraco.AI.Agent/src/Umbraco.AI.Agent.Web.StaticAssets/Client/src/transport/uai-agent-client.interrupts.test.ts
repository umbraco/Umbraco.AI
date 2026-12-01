import { describe, expect, it, vi } from "vitest";
import { Observable, type Subscriber } from "rxjs";
import { UaiAgentClient } from "./uai-agent-client.js";
import type { AgentTransport, RunFinishedEvent } from "./types.js";

function runWith(outcome: unknown) {
    let subscriber: Subscriber<unknown> | undefined;
    const transport = {
        setMessages: () => {},
        abortRun: vi.fn(),
        run: () => new Observable<unknown>((s) => void (subscriber = s)),
    } as unknown as AgentTransport;
    const onRunFinished = vi.fn<(event: RunFinishedEvent) => void>();
    const client = new UaiAgentClient(transport, { onRunFinished });
    client.sendMessage([{ id: "u1", role: "user", content: "hi", timestamp: new Date() }]);
    subscriber?.next({ type: "RUN_FINISHED", threadId: "t", runId: "r", outcome });
    return onRunFinished;
}

const approval = (callId: string) => ({
    type: "interrupt",
    id: `approval:${callId}`,
    reason: "human_approval",
    toolCallId: callId,
});

describe("Run finished with interrupts", () => {
    it("surfaces every interrupt, in order", () => {
        const onRunFinished = runWith({ type: "interrupt", interrupts: [approval("a"), approval("b"), approval("c")] });

        expect(onRunFinished.mock.calls[0][0].interrupts?.map((i) => i.id)).toEqual([
            "approval:a",
            "approval:b",
            "approval:c",
        ]);
    });

    it("keeps `interrupt` as the first one", () => {
        const onRunFinished = runWith({ type: "interrupt", interrupts: [approval("a"), approval("b")] });

        expect(onRunFinished.mock.calls[0][0].interrupt?.id).toBe("approval:a");
    });

    it("carries each interrupt's tool call id in its payload", () => {
        const onRunFinished = runWith({ type: "interrupt", interrupts: [approval("a"), approval("b")] });

        expect(onRunFinished.mock.calls[0][0].interrupts?.map((i) => i.payload?.toolCallId)).toEqual(["a", "b"]);
    });
});
