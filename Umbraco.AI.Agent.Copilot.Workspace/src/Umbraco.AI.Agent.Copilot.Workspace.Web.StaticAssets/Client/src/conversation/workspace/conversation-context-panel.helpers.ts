import type { UaiMemoryModel } from "@umbraco-ai/agent";
import type { ConversationShareResponseModel, UaiConversationDetailModel } from "../types.js";

/**
 * The conversation id the "Shared with" section should fetch `GET .../shares` for, or `undefined`
 * when there's nothing to show: a recipient's read-only shared view (`GET .../shares` is owner-only),
 * an archived conversation (also `readonly`), or an unsaved draft (no id yet). Pulled out as a pure
 * function so the panel's gating logic — "owner's own persisted, non-readonly conversation only" —
 * is independently testable without mounting the element.
 */
export function uaiSharesConversationId(conversation: UaiConversationDetailModel | undefined): string | undefined {
    return conversation && !conversation.readonly ? conversation.id : undefined;
}

/**
 * Stable sort for the "Shared with" list — by recipient display name — so the list order doesn't
 * reshuffle on every refetch as server-side ordering or `dateShared` ties vary. `GET .../shares`
 * doesn't document a required order (SPEC.md), so this is the section's own choice.
 */
export function uaiSortShares(shares: ConversationShareResponseModel[]): ConversationShareResponseModel[] {
    return [...shares].sort((a, b) => a.userName.localeCompare(b.userName));
}

/**
 * Optimistically drops a revoked recipient from the locally held list so the row disappears
 * immediately on click, without waiting for a refetch.
 */
export function uaiRemoveShare(
    shares: ConversationShareResponseModel[],
    userKey: string,
): ConversationShareResponseModel[] {
    return shares.filter((s) => s.userKey !== userKey);
}

/**
 * Whether the panel shows the Memory section. `memories` is undefined until the fetch succeeded, so a 404
 * (a Snapshot or revoked recipient) or a failure keeps it hidden. A recipient with a Live share sees it as
 * soon as the server allows the read. A chat in a project never shows it (project chats use the project's
 * memory, on the project's own tab). An owner sees it once the chat is shared, or while the chat still
 * holds memories from an earlier share (memory only ever lands in a chat's own space after a share).
 */
export function uaiShowMemorySection(
    conversation: UaiConversationDetailModel | undefined,
    shares: ConversationShareResponseModel[],
    memories: UaiMemoryModel[] | undefined,
): boolean {
    if (!conversation?.id || !memories || conversation.projectId) return false;
    if (conversation.isShared) return true;
    return shares.length > 0 || memories.length > 0;
}

/** The "Saved by, date" line under a memory row. `deletedUser` is the already-localized fallback name. */
export function uaiMemoryRowDetail(
    memory: UaiMemoryModel,
    deletedUser: string,
    formatDate: (iso: string) => string,
): string {
    return `${memory.savedBy?.name ?? deletedUser}, ${formatDate(memory.dateCreated)}`;
}

/** Whether the share picker should warn about memory: this chat has some, or its project does. */
export function uaiShareHasMemory(chatMemories: UaiMemoryModel[] | undefined, projectHasMemory: boolean): boolean {
    return (chatMemories?.length ?? 0) > 0 || projectHasMemory;
}
