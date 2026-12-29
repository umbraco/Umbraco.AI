// Test double for the hub, shared by the hub specs.
import { BehaviorSubject, Subject } from "@umbraco-cms/backoffice/external/rxjs";
import type { UaiHubEvent, UaiWorkspaceHub } from "./hub.types.js";

export class FakeHub implements UaiWorkspaceHub {
    readonly events = new Subject<UaiHubEvent>();
    readonly connected = new BehaviorSubject(true);
    readonly events$ = this.events.asObservable();
    readonly connected$ = this.connected.asObservable();
    calls: Array<{ method: string; args: unknown[] }> = [];
    wanted = 0;
    /** Per method: what the next invoke returns. */
    handlers: Record<string, (...args: unknown[]) => unknown> = {};

    get isConnected() {
        return this.connected.value;
    }

    want() {
        this.wanted++;
    }

    async invoke<T>(method: string, ...args: unknown[]): Promise<T> {
        if (!this.isConnected) throw new Error("Not connected");
        this.calls.push({ method, args });
        return (await this.handlers[method]?.(...args)) as T;
    }

    named(method: string) {
        return this.calls.filter((c) => c.method === method);
    }
}
