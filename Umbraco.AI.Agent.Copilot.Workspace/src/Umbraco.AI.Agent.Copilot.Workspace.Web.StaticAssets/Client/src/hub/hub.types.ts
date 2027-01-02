import type { Observable } from "@umbraco-cms/backoffice/external/rxjs";

/** The wire shapes of the Copilot Workspace hub. */
export interface UaiHubQueuedMessage {
    id: string;
    senderUserKey: string;
    senderName: string;
    content: string;
    dateQueued: string;
    /** It gets no turn until its sender has answered a tool approval request. */
    waitingForApproval?: boolean;
}

/** A message the sender of a run sent with it, shown until the saved one can be read. */
export interface UaiHubSentMessage {
    messageId: string;
    text: string;
    attachmentNames: string[];
}

export interface UaiHubActiveRun {
    runId: string;
    senderUserKey: string;
    senderName: string;
    messages?: UaiHubSentMessage[] | null;
}

export interface UaiHubWatchState {
    activeRun?: UaiHubActiveRun | null;
    queue: UaiHubQueuedMessage[];
}

export type UaiHubEvent =
    | { type: "typing"; conversationId: string; userKey: string; userName: string }
    | ({ type: "runStarted"; conversationId: string } & UaiHubActiveRun)
    | ({
          type: "userMessage";
          conversationId: string;
          runId: string;
          senderUserKey: string;
          senderName: string;
      } & UaiHubSentMessage)
    | { type: "aguiEvent"; conversationId: string; runId: string; seq: number; event: unknown }
    | { type: "runFinished"; conversationId: string; runId: string; failed: boolean }
    | { type: "queueChanged"; conversationId: string; queue: UaiHubQueuedMessage[] }
    | { type: "yourTurn"; conversationId: string; itemId: string }
    | { type: "conversationChanged"; conversationId: string; change: string }
    | { type: "projectChanged"; projectId: string; change: string }
    | { type: "accessRemoved"; conversationId?: string | null; projectId?: string | null };

export const UAI_HUB_EVENT_TYPES: ReadonlyArray<UaiHubEvent["type"]> = [
    "typing",
    "runStarted",
    "userMessage",
    "aguiEvent",
    "runFinished",
    "queueChanged",
    "yourTurn",
    "conversationChanged",
    "projectChanged",
    "accessRemoved",
];

/** What the chat and the queue need from the live connection. */
export interface UaiWorkspaceHub {
    readonly events$: Observable<UaiHubEvent>;
    /** Emits the current state on subscribe, then every change. `true` again after each reconnect. */
    readonly connected$: Observable<boolean>;
    readonly isConnected: boolean;
    /** Asks for a connection. It never throws and never has to succeed. */
    want(): void;
    /** Rejects when not connected, or when the server refuses the call. */
    invoke<T = void>(method: string, ...args: unknown[]): Promise<T>;
}

/** The server's refusal text, or undefined when the call failed for another reason, such as a lost connection. */
export function uaiHubRefusal(error: unknown): string | undefined {
    const message = error instanceof Error ? error.message : "";
    const marker = "HubException: ";
    const index = message.indexOf(marker);
    return index < 0 ? undefined : message.slice(index + marker.length);
}

/** User keys and ids can differ in casing between the hub, the API and the current user. */
export function uaiSameKey(a: string | null | undefined, b: string | null | undefined): boolean {
    return !!a && !!b && a.toLowerCase() === b.toLowerCase();
}
