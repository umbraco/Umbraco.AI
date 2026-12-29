import type { ConversationResponseModel } from "../conversation/types.js";
import { uaiSteadyOrder } from "../conversation/steady-order.js";
import type { UaiSidebarModel } from "../conversation/grouping.js";

/** How many of a project's chats the sidebar shows, and adds with each "Load more". */
export const UAI_PROJECT_CHATS_PAGE_SIZE = 10;

/** What has been read of one expanded project's chats. */
export interface UaiProjectChatsPage {
    /** How many the user asked to see. */
    shown: number;
    /** How many the last read asked for, pinned chats included. */
    asked: number;
    rows?: ConversationResponseModel[];
    /** Read past `rows`, only to keep a row new ones have pushed off them. */
    further?: ConversationResponseModel[];
    total: number;
    loading: boolean;
    /** True when the last read failed. */
    failed?: boolean;
    /** The newest read wins. */
    read: number;
}

/**
 * What an expanded project lists: the chats read for it and the open chat, even when it isn't among them,
 * without those the Pinned group lists. A pinned chat that group doesn't have stays here.
 */
export function uaiProjectChats(
    page: UaiProjectChatsPage | undefined,
    open: ConversationResponseModel | undefined,
    pinned: ReadonlySet<string>,
) {
    const unpinned = page?.rows?.filter((c) => !pinned.has(c.id)) ?? [];
    const conversations = unpinned.slice(0, page?.shown);
    if (open && !pinned.has(open.id) && !conversations.some((c) => c.id === open.id)) conversations.push(open);
    return {
        conversations,
        isLoading: page?.loading ?? false,
        hasFailed: !!page?.failed && !page.rows && !page.loading,
        hasMore: !!page?.rows && (page.total > page.rows.length || unpinned.length > page.shown),
    };
}

/**
 * The new model in the order of the one on screen. `known` is every chat read that still matches, which lets
 * one pushed off its list's page keep its row. See {@link uaiSteadyOrder}.
 */
export function uaiSteadySidebar(
    shown: UaiSidebarModel,
    fresh: UaiSidebarModel,
    known: readonly ConversationResponseModel[],
): UaiSidebarModel {
    // A closed project's chats aren't on screen, so none of them has a place to keep.
    const before = new Map(shown.projects.filter((p) => p.isOpen).map((p) => [p.projectId, p.conversations]));
    const byId = (c: ConversationResponseModel) => c.id;
    const projects = new Set(fresh.projects.map((p) => p.projectId));
    const unpinned = known.filter((c) => !c.isPinned);
    return {
        ...fresh,
        pinned: uaiSteadyOrder(
            shown.pinned,
            fresh.pinned,
            byId,
            known.filter((c) => c.isPinned),
        ),
        recent: uaiSteadyOrder(
            shown.recent,
            fresh.recent,
            byId,
            unpinned.filter((c) => !c.projectId || !projects.has(c.projectId)),
        ),
        projects: uaiSteadyOrder(shown.projects, fresh.projects, (p) => p.projectId).map((project) => ({
            ...project,
            // `shown` entries have been swapped for fresh ones, so their old rows come from `before`.
            conversations: uaiSteadyOrder(
                before.get(project.projectId) ?? [],
                project.conversations,
                byId,
                unpinned.filter((c) => c.projectId === project.projectId),
            ),
        })),
    };
}
