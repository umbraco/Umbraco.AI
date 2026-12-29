/**
 * What a chat shared between several people adds. All of it is optional: a surface where only one person
 * takes part supplies none of it. Every name and text here comes from another person, so it is only ever
 * rendered as plain text.
 */

/** Who sent a user message. */
export interface UaiChatSender {
    name: string;
    /** The signed-in user's own messages look as they always have. */
    isCurrentUser: boolean;
}

/** Where a tool call that needs someone's approval stands. */
export interface UaiToolApproval {
    toolCallId: string;
    /** "Unconfirmed" is approved and started, with no saved outcome. */
    status: "Waiting" | "Approved" | "Denied" | "Cancelled" | "Unconfirmed";
    cancelReason?: "NotAnswered" | "SameAction" | "AccessChanged";
    /** Who asked, and so who alone can answer. */
    userName?: string;
    isCurrentUser: boolean;
    // What a waiting request's card shows its asker. Without them it shows the tool's name and arguments.
    title?: string;
    message?: string;
    /** When set, it has to be typed before the call can be approved. */
    confirmPhrase?: string;
}

/** The user's answer to one waiting tool call. */
export interface UaiApprovalAnswer {
    toolCallId: string;
    approved: boolean;
}

/** A message waiting for its turn, shown under the thread. */
export interface UaiQueuedMessage {
    id: string;
    text: string;
    /** File names, when the surface knows them. */
    attachmentNames?: string[];
    senderName?: string;
    /** Only the user's own queued messages can be edited or deleted. */
    isCurrentUser: boolean;
    /** The sender's message is held until they answer a tool approval request in the chat. */
    waitingForApproval?: boolean;
}

/** A queued message handed back to the composer to be edited. */
export interface UaiQueuedDraft {
    text: string;
    /** As passed to `sendUserMessage`. Files with inline data go back into the composer. */
    contentParts?: import("@umbraco-ai/agent").UaiInputContent[];
}

/** Someone else's reply that is in progress. */
export interface UaiObservedReply {
    /** Who the reply is for. */
    userName: string;
    /** False when the reply can't be shown as it arrives: the chat was opened mid-reply, or events were lost. */
    isStreaming: boolean;
}
