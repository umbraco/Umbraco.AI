import { BehaviorSubject, Subject } from "@umbraco-cms/backoffice/external/rxjs";
import { UAI_HUB_EVENT_TYPES, type UaiHubEvent, type UaiWorkspaceHub } from "./hub.types.js";

/** The parts of a SignalR `HubConnection` used here. */
export interface UaiHubTransport {
    on(name: string, handler: (payload: unknown) => void): void;
    onclose(handler: () => void): void;
    start(): Promise<void>;
    invoke(method: string, ...args: unknown[]): Promise<unknown>;
}

export interface UaiHubConnectionOptions {
    create(): Promise<UaiHubTransport>;
    /** False while connecting would refresh an idle user's session. */
    canConnect(): boolean;
    /** False when nothing is watched or held, so a closed connection stays closed. */
    isNeeded(): boolean;
}

const RETRY_DELAYS_MS = [0, 2000, 10000, 30000, 60000];
/** A connection that lived this long was fine, so the next retry is immediate. */
const STABLE_MS = 10000;

/**
 * One connection to the hub per tab. It restarts itself, because the server closes it each time the access
 * token expires, and SignalR's automatic reconnect doesn't cover every way that happens.
 */
export class UaiHubConnection implements UaiWorkspaceHub {
    #options: UaiHubConnectionOptions;
    #transport?: UaiHubTransport;
    #events = new Subject<UaiHubEvent>();
    #connected = new BehaviorSubject(false);
    readonly events$ = this.#events.asObservable();
    readonly connected$ = this.#connected.asObservable();

    #starting = false;
    #timer?: ReturnType<typeof setTimeout>;
    #attempts = 0;
    #connectedAt = 0;
    /** An attempt is due, but not allowed until {@link wake}. */
    #waiting = false;

    constructor(options: UaiHubConnectionOptions) {
        this.#options = options;
    }

    get isConnected(): boolean {
        return this.#connected.value;
    }

    want(): void {
        if (this.isConnected || this.#starting || this.#timer !== undefined) return;
        void this.#start();
    }

    /** The user is active or the session was renewed: an attempt held back can go now. */
    wake(): void {
        if (this.#waiting && this.#options.isNeeded() && this.#options.canConnect()) this.want();
    }

    async invoke<T = void>(method: string, ...args: unknown[]): Promise<T> {
        if (!this.isConnected || !this.#transport) throw new Error("The hub is not connected.");
        return (await this.#transport.invoke(method, ...args)) as T;
    }

    async #start(): Promise<void> {
        if (!this.#options.canConnect()) {
            this.#waiting = true;
            return;
        }
        this.#waiting = false;
        this.#starting = true;
        try {
            const transport = await this.#options.create();
            for (const type of UAI_HUB_EVENT_TYPES) {
                transport.on(type, (payload) => this.#events.next({ ...(payload as object), type } as UaiHubEvent));
            }
            transport.onclose(() => this.#closed(transport));
            await transport.start();
            this.#transport = transport;
            this.#connectedAt = Date.now();
            this.#starting = false;
            this.#connected.next(true);
        } catch {
            // Never logged: the address holds the access token parameter.
            this.#starting = false;
            this.#attempts = Math.max(this.#attempts, 1);
            this.#retry();
        }
    }

    #closed(transport: UaiHubTransport): void {
        if (transport !== this.#transport) return;
        this.#transport = undefined;
        if (Date.now() - this.#connectedAt >= STABLE_MS) this.#attempts = 0;
        else this.#attempts = Math.max(this.#attempts, 1);
        this.#connected.next(false);
        this.#retry();
    }

    #retry(): void {
        if (!this.#options.isNeeded()) return;
        const delay = RETRY_DELAYS_MS[Math.min(this.#attempts, RETRY_DELAYS_MS.length - 1)];
        this.#attempts++;
        this.#timer = setTimeout(() => {
            this.#timer = undefined;
            if (this.#options.isNeeded()) void this.#start();
        }, delay);
    }
}
