import type { UaiChatMessage } from "@umbraco-ai/agent-ui";
import type { UaiCollaborativeQueue } from "./collaborative-queue.controller.js";

/** What handling a failed run needs from the open chat. */
export interface UaiRefusedRunChat {
    conversationId?: string;
    /** True when the hub can give this chat's queued messages a turn. */
    canQueue: boolean;
    queue?: UaiCollaborativeQueue;
    reload(): void;
    checkAccess(): void;
    notify(termKey: string): void;
    /** The user's waiting approval requests on screen when the message was typed. */
    seenRequests?(messageId: string): string[] | undefined;
}

/**
 * Decides what a failed run leaves in the thread. Returns true when it is taken over here, so no error is
 * shown; a message is then held in the queue, never dropped.
 */
export function uaiHandleRunRefused(
    error: Error,
    message: UaiChatMessage | undefined,
    chat: UaiRefusedRunChat,
): boolean {
    const status = (error as { status?: number }).status;
    const { conversationId: id, queue } = chat;
    const queued = !!(id && message && queue?.isSending(id, message.id));

    // Another reply holds the chat.
    if (status === 409) {
        if (queued) {
            queue!.sendRefused(id!, message!.id);
        } else if (message) {
            // Without the hub nothing would give it a turn, so the thread keeps it and shows why.
            if (!chat.canQueue) return false;
            const seen = chat.seenRequests?.(message.id);
            queue!.add(id!, message.content, message.contentParts, message.id, seen);
        } else {
            chat.notify("uaiCopilotWorkspace_replyRunning");
        }
        chat.reload();
        return true;
    }

    // Any other failure leaves the queue: the thread keeps the message and shows why.
    if (queued) queue!.sendFailed(id!, message!.id);
    if (status === 403 && !message) {
        chat.notify("uaiCopilotWorkspace_approvalClosed");
        chat.reload();
        return true;
    }
    if (status === 404) chat.checkAccess();
    return false;
}
