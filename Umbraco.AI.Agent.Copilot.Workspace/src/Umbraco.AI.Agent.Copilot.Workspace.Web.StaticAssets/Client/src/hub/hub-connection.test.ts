import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { UaiHubConnection, type UaiHubTransport } from "./hub-connection.js";
import type { UaiHubEvent } from "./hub.types.js";

class FakeTransport implements UaiHubTransport {
    handlers = new Map<string, (payload: unknown) => void>();
    close?: () => void;
    starts = 0;
    fail = false;
    on(name: string, handler: (payload: unknown) => void) {
        this.handlers.set(name, handler);
    }
    onclose(handler: () => void) {
        this.close = handler;
    }
    async start() {
        this.starts++;
        if (this.fail) throw new Error("refused");
    }
    async invoke() {
        return "ok";
    }
}

describe("UaiHubConnection", () => {
    let transports: FakeTransport[];
    let allowed: boolean;
    let needed: boolean;
    let failing: boolean;
    let connection: UaiHubConnection;
    let states: boolean[];

    const starts = () => transports.reduce((sum, t) => sum + t.starts, 0);

    beforeEach(() => {
        vi.useFakeTimers();
        transports = [];
        allowed = true;
        needed = true;
        failing = false;
        connection = new UaiHubConnection({
            create: async () => {
                const transport = new FakeTransport();
                transport.fail = failing;
                transports.push(transport);
                return transport;
            },
            canConnect: () => allowed,
            isNeeded: () => needed,
        });
        states = [];
        connection.connected$.subscribe((connected) => states.push(connected));
    });

    afterEach(() => vi.useRealTimers());

    it("connects when wanted, once", async () => {
        connection.want();
        connection.want();
        await vi.advanceTimersByTimeAsync(0);
        expect(starts()).toBe(1);
        expect(connection.isConnected).toBe(true);
    });

    it("passes hub messages on with their type", async () => {
        const events: UaiHubEvent[] = [];
        connection.events$.subscribe((event) => events.push(event));
        connection.want();
        await vi.advanceTimersByTimeAsync(0);
        transports[0].handlers.get("yourTurn")!({ conversationId: "c", itemId: "i" });
        expect(events).toEqual([{ type: "yourTurn", conversationId: "c", itemId: "i" }]);
    });

    it("starts again when the connection closes", async () => {
        connection.want();
        await vi.advanceTimersByTimeAsync(20000);
        transports[0].close!();
        await vi.advanceTimersByTimeAsync(0);
        expect(starts()).toBe(2);
        expect(states).toEqual([false, true, false, true]);
    });

    it("waits longer each time when it cannot connect", async () => {
        failing = true;
        connection.want();
        await vi.advanceTimersByTimeAsync(1999);
        expect(starts()).toBe(1);
        await vi.advanceTimersByTimeAsync(1);
        expect(starts()).toBe(2);
        await vi.advanceTimersByTimeAsync(9999);
        expect(starts()).toBe(2);
        await vi.advanceTimersByTimeAsync(1);
        expect(starts()).toBe(3);
    });

    it("backs off when a connection is closed as soon as it opens", async () => {
        connection.want();
        await vi.advanceTimersByTimeAsync(0);
        transports[0].close!();
        await vi.advanceTimersByTimeAsync(1000);
        expect(starts()).toBe(1);
        await vi.advanceTimersByTimeAsync(1000);
        expect(starts()).toBe(2);
    });

    it("does not start while the user is idle with an expired token, until woken", async () => {
        allowed = false;
        connection.want();
        await vi.advanceTimersByTimeAsync(600000);
        expect(starts()).toBe(0);
        allowed = true;
        connection.wake();
        await vi.advanceTimersByTimeAsync(0);
        expect(starts()).toBe(1);
    });

    it("stays closed when nothing needs it", async () => {
        connection.want();
        await vi.advanceTimersByTimeAsync(20000);
        needed = false;
        transports[0].close!();
        await vi.advanceTimersByTimeAsync(600000);
        expect(starts()).toBe(1);
    });

    // The Copilot Workspace sidebar was left while the user was idle: activity elsewhere must not reconnect.
    it("stays closed on activity when nothing needs it any more", async () => {
        allowed = false;
        connection.want();
        needed = false;
        allowed = true;

        connection.wake();
        await vi.advanceTimersByTimeAsync(600000);

        expect(starts()).toBe(0);
    });

    it("waits for the user, then reconnects, while something still needs it", async () => {
        connection.want();
        await vi.advanceTimersByTimeAsync(20000);
        allowed = false;
        transports[0].close!();
        await vi.advanceTimersByTimeAsync(600000);
        const idle = starts();
        allowed = true;

        connection.wake();
        await vi.advanceTimersByTimeAsync(0);

        expect([idle, starts()]).toEqual([1, 2]);
    });

    it("rejects calls while closed", async () => {
        await expect(connection.invoke("Watch", "c")).rejects.toThrow();
    });
});
