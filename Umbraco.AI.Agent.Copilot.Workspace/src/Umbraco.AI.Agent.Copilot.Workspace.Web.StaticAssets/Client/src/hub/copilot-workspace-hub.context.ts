import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import { HubConnectionBuilder, HttpTransportType, LogLevel } from "@umbraco-cms/backoffice/external/signalr";
import { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UMB_SERVER_CONTEXT } from "@umbraco-cms/backoffice/server";
import { UaiCollaborativeQueue, type UaiQueueNotice } from "./collaborative-queue.controller.js";
import { uaiSendDetached } from "./detached-send.js";
import { UaiHubConnection, type UaiHubTransport } from "./hub-connection.js";
import { uaiWatchActivity } from "./user-activity.js";

const HUB_PATH = "/umbraco/ai/copilot-workspace-hub";
/** Input this recent counts as the user being there. */
const ACTIVE_MS = 30000;

const NOTICE_KEYS: Record<UaiQueueNotice, string> = {
    refused: "uaiCopilotWorkspace_queueRefused",
    tooLong: "uaiCopilotWorkspace_queueTooLong",
    sendFailed: "uaiCopilotWorkspace_queueSendFailed",
    replyFailed: "uaiCopilotWorkspace_queueReplyFailed",
    lost: "uaiCopilotWorkspace_queueLost",
};

/**
 * The tab's live connection to the Copilot Workspace and the messages it holds. A global context, so both
 * outlive the chat that is open. Nothing connects until a chat asks.
 */
export class UaiCopilotWorkspaceHubContext extends UmbContextBase {
    #localize = new UmbLocalizationController(this);
    #authContext?: typeof UMB_AUTH_CONTEXT.TYPE;
    #serverContext?: typeof UMB_SERVER_CONTEXT.TYPE;
    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;
    #userKey?: string;
    #accessExpiresAt = 0;
    #activeAt = 0;
    #watchers = 0;
    #stopWatchingActivity: () => void;

    readonly connection: UaiHubConnection;
    readonly queue: UaiCollaborativeQueue;

    #onActivity = () => {
        this.#activeAt = Date.now();
        this.connection.wake();
    };

    constructor(host: UmbControllerHost) {
        super(host, UAI_COPILOT_WORKSPACE_HUB_CONTEXT);

        this.connection = new UaiHubConnection({
            create: () => this.#createTransport(),
            canConnect: () => this.#canConnect(),
            isNeeded: () => this.#watchers > 0 || this.queue.isHolding,
        });
        this.queue = new UaiCollaborativeQueue(this.connection, {
            sendDetached: uaiSendDetached,
            notify: (notice, detail) => this.notify(NOTICE_KEYS[notice], detail),
        });

        this.connection.events$.subscribe((event) => {
            if (event.type === "queueChanged") this.queue.serverQueue(event.conversationId, event.queue);
            else if (event.type === "yourTurn") this.queue.yourTurn(event.conversationId, event.itemId);
            else if (event.type === "accessRemoved") {
                if (event.conversationId) this.queue.drop(event.conversationId);
                else this.queue.recheck();
            } else if (event.type === "conversationChanged") this.queue.recheck(event.conversationId);
        });

        this.consumeContext(UMB_AUTH_CONTEXT, (context) => {
            this.#authContext = context;
            this.observe(context?.session$, (session) => {
                this.#accessExpiresAt = (session?.accessTokenExpiresAt ?? 0) * 1000;
                this.connection.wake();
            });
        });
        this.consumeContext(UMB_SERVER_CONTEXT, (context) => {
            this.#serverContext = context;
            this.connection.wake();
        });
        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => (this.#notificationContext = context));
        this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
            this.observe(context?.unique, (unique) => (this.#userKey = unique));
        });

        this.#stopWatchingActivity = uaiWatchActivity(this.#onActivity);
    }

    get currentUserKey(): string | undefined {
        return this.#userKey;
    }

    /** A chat is watching, which keeps the connection up. Returns the call that ends it. */
    addWatcher(): () => void {
        this.#watchers++;
        let removed = false;
        return () => {
            if (!removed) this.#watchers--;
            removed = true;
        };
    }

    notify(termKey: string, detail?: string): void {
        this.#notificationContext?.peek("warning", {
            data: { message: this.#localize.term(termKey, detail ?? "") },
        });
    }

    // Asking for a token refreshes an expired one, which would keep an idle user signed in. So that only
    // happens when they are using the page.
    #canConnect(): boolean {
        if (!this.#authContext || !this.#serverContext) return false;
        if (this.#accessExpiresAt > Date.now() + 5000) return true;
        const active = document.visibilityState === "visible" && Date.now() - this.#activeAt < ACTIVE_MS;
        return active && this.#authContext.isSessionValid();
    }

    async #createTransport(): Promise<UaiHubTransport> {
        const skipNegotiation = this.#serverContext!.getServerConnection()?.getSignalRSkipNegotiation() ?? false;
        const connection = new HubConnectionBuilder()
            .withUrl(`${this.#serverContext!.getServerUrl()}${HUB_PATH}`, {
                accessTokenFactory: () => (this.#canConnect() ? this.#authContext!.getLatestToken() : "[redacted]"),
                ...(skipNegotiation ? { skipNegotiation: true, transport: HttpTransportType.WebSockets } : {}),
            })
            // Its own logging would print the address, token parameter included.
            .configureLogging(LogLevel.None)
            .build();
        return connection;
    }

    override destroy(): void {
        this.#stopWatchingActivity();
        super.destroy();
    }
}

export const UAI_COPILOT_WORKSPACE_HUB_CONTEXT = new UmbContextToken<UaiCopilotWorkspaceHubContext>(
    "UaiCopilotWorkspaceHubContext",
);

export default UaiCopilotWorkspaceHubContext;
