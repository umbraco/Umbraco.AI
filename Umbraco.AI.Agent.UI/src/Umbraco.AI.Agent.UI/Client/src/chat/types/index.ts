/**
 * Shared domain types for chat features.
 * Re-exported from @umbraco-ai/agent for convenience.
 */

import type { UaiChatMessage as UaiAgentChatMessage } from "@umbraco-ai/agent";
import type { UaiChatSender, UaiToolApproval } from "./collaboration.types.js";

/** A chat message as the chat UI shows it. */
export interface UaiChatMessage extends UaiAgentChatMessage {
    /** Who sent a user message. Unset where only one person takes part. */
    sender?: UaiChatSender;
    /** Where this message's tool calls that need approval stand. */
    toolApprovals?: UaiToolApproval[];
}

export type {
    UaiChatSender,
    UaiToolApproval,
    UaiApprovalAnswer,
    UaiQueuedMessage,
    UaiQueuedDraft,
    UaiObservedReply,
} from "./collaboration.types.js";

export type {
    UaiToolCallStatus,
    UaiToolCallInfo,
    UaiInterruptInfo,
    UaiInterruptOption,
    UaiAgentState,
    UaiInputContent,
    UaiTextInputContent,
    UaiImageInputContent,
    UaiAudioInputContent,
    UaiVideoInputContent,
    UaiDocumentInputContent,
    UaiInputContentSource,
    UaiInputContentDataSource,
    UaiInputContentUrlSource,
} from "@umbraco-ai/agent";

export { classifyContentKind } from "@umbraco-ai/agent";

/**
 * Agent item for agent selector in chat surfaces.
 */
export interface UaiAgentItem {
    id: string;
    name: string;
    alias: string;
}
