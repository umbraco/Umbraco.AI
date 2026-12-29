import { beforeEach, describe, expect, it, vi } from "vitest";
import type { UaiChatMessage } from "@umbraco-ai/agent-ui";
import { uaiHandleRunRefused, type UaiRefusedRunChat } from "./run-refused.js";

const failure = (status?: number) => Object.assign(new Error("no"), { status });
const message = { id: "m1", role: "user", content: "hello", timestamp: new Date() } as UaiChatMessage;

describe("uaiHandleRunRefused", () => {
    const queue = { isSending: vi.fn(), sendRefused: vi.fn(), sendFailed: vi.fn(), add: vi.fn() };
    let chat: UaiRefusedRunChat;

    beforeEach(() => {
        Object.values(queue).forEach((mock) => mock.mockReset());
        chat = {
            conversationId: "c",
            canQueue: true,
            queue: queue as never,
            reload: vi.fn(),
            checkAccess: vi.fn(),
            notify: vi.fn(),
        };
    });

    it("queues a message refused because a reply runs, under the same id", () => {
        const taken = uaiHandleRunRefused(failure(409), message, chat);
        expect([taken, queue.add.mock.calls[0]]).toEqual([true, ["c", "hello", undefined, "m1", undefined]]);
    });

    it("queues it as typed after seeing the request", () => {
        chat.seenRequests = (id) => (id === "m1" ? ["call-1"] : undefined);
        uaiHandleRunRefused(failure(409), message, chat);
        expect(queue.add.mock.calls[0][4]).toEqual(["call-1"]);
    });

    it("leaves the message in the thread when the hub cannot queue it", () => {
        chat.canQueue = false;
        expect([uaiHandleRunRefused(failure(409), message, chat), queue.add.mock.calls.length]).toEqual([false, 0]);
    });

    it("keeps a queued message queued on 409", () => {
        queue.isSending.mockReturnValue(true);
        uaiHandleRunRefused(failure(409), message, chat);
        expect([queue.sendRefused.mock.calls[0], queue.add.mock.calls.length]).toEqual([["c", "m1"], 0]);
    });

    it.each([400, 403, undefined])("shows the error and unqueues a queued message on %s", (status) => {
        queue.isSending.mockReturnValue(true);
        const taken = uaiHandleRunRefused(failure(status), message, chat);
        expect([taken, queue.sendFailed.mock.calls[0]]).toEqual([false, ["c", "m1"]]);
    });

    it("says an approval is closed and reloads on 403", () => {
        const taken = uaiHandleRunRefused(failure(403), undefined, chat);
        expect([taken, vi.mocked(chat.reload).mock.calls.length]).toEqual([true, 1]);
    });

    it("checks access on 404", () => {
        uaiHandleRunRefused(failure(404), message, chat);
        expect(chat.checkAccess).toHaveBeenCalled();
    });
});
