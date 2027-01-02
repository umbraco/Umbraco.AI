import type { UaiMemoryModel } from "@umbraco-ai/agent";
import type { ConversationShareResponseModel, UaiConversationDetailModel } from "../types.js";

/**
 * The conversation id the "Shared with" section should fetch `GET .../shares` for, or `undefined`
 * when there's nothing to show: a Viewer's read-only shared view (they can't list the shares),
 * an archived conversation (also `readonly`), or an unsaved draft (no id yet). Pulled out as a pure
 * function so the panel's gating logic — "a persisted conversation the user takes part in" —
 * is independently testable without mounting the element.
 */
export function uaiSharesConversationId(conversation: UaiConversationDetailModel | undefined): string | undefined {
    return conversation && !conversation.readonly ? conversation.id : undefined;
}

/** Changes whenever the "Shared with" list has to be read again. */
export function uaiSharesKey(conversation: UaiConversationDetailModel | undefined): string | undefined {
    const id = uaiSharesConversationId(conversation);
    return id ? `${id}|${conversation?.access}|${conversation?.startedByUserKey}` : undefined;
}

/**
 * The lang key saying why a hand-over failed. A 400 means the person doesn't qualify, which for a chat in a
 * project means taking part in the project, not only being on the chat.
 */
export function uaiMakeOwnerErrorKey(error: unknown, inProject: boolean): string {
    const failed = error as { status?: number; problemDetails?: { status?: number } } | undefined;
    if ((failed?.problemDetails?.status ?? failed?.status) !== 400) return "uaiCopilotWorkspace_shareMakeOwnerFailed";
    return inProject
        ? "uaiCopilotWorkspace_shareMakeOwnerNeedsProject"
        : "uaiCopilotWorkspace_shareMakeOwnerNotCollaborator";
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
 * soon as the server allows the read. A chat with a `projectId` never shows it (project chats use the project's
 * memory, on the project's own tab). A shared view, and a member with no access to the project, get no
 * `projectId`, so they do see it for a project chat: the chat's own space. A collaborator's chat is shared by definition, so they keep the section
 * when the chat is archived, when the shares aren't listed. An owner sees it once the chat is shared, or while
 * the chat still holds memories from an earlier share (memory only ever lands in a chat's own space after a
 * share).
 */
export function uaiShowMemorySection(
    conversation: UaiConversationDetailModel | undefined,
    shares: ConversationShareResponseModel[],
    memories: UaiMemoryModel[] | undefined,
): boolean {
    if (!conversation?.id || !memories || conversation.projectId) return false;
    if (conversation.isShared || conversation.access === "Collaborator") return true;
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
