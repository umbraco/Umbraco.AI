import type { ConversationResponseModel } from "./types.js";

/** A project node in the sidebar tree, with its (unpinned) conversations. */
export interface UaiSidebarProject {
    projectId: string;
    name: string;
    conversations: ConversationResponseModel[];
    /** Set for the user's own project once anyone is on it. */
    hasActiveShares?: boolean;
    /** The owner's name, for a project shared with the user. */
    sharedByOwner?: string;
    /** Set by the sidebar: whether the node is expanded. */
    isOpen?: boolean;
    isLoading?: boolean;
    /** True when none of its chats could be read. */
    hasFailed?: boolean;
    /** True when "Load more" has something to add. */
    hasMore?: boolean;
}

/**
 * The sidebar's three regions:
 *  - `pinned` — pinned conversations (from any project), floated to the top;
 *  - `projects` — one collapsible node per project (empty projects included), most-recently-active
 *    first, empty ones last (by name);
 *  - `recent` — the flat, most-recent-first list of conversations that belong to no project (or whose
 *    project is unknown, e.g. still loading or deleted).
 */
export interface UaiSidebarModel {
    pinned: ConversationResponseModel[];
    projects: UaiSidebarProject[];
    recent: ConversationResponseModel[];
    /** True when there is nothing at all to show. */
    isEmpty: boolean;
}

/**
 * An archived conversation as shown in the sidebar's Archived (recycle-bin) node: a flat entry that has
 * left its project grouping but carries the project's display name as a chip so the "where it came from"
 * signal survives. `projectName` is undefined for loose conversations or a project still loading/deleted.
 */
export interface UaiArchivedConversation {
    conversation: ConversationResponseModel;
    projectName?: string;
    /** Archived for everyone, on a chat others can see. */
    isForEveryone?: boolean;
    /** A Viewer also has a share of the chat itself, so there is a leave to offer. */
    hasOwnShare?: boolean;
}

/** The last message, or the created date for a chat with none. Renaming doesn't move a chat. */
function activityTime(c: ConversationResponseModel): number {
    const stamp = c.lastMessageAt ?? c.dateCreated;
    const t = stamp ? Date.parse(stamp) : NaN;
    return Number.isFinite(t) ? t : 0;
}

function byActivityDesc(a: ConversationResponseModel, b: ConversationResponseModel): number {
    return activityTime(b) - activityTime(a);
}

/**
 * Shapes conversations for the tree sidebar. `projectNames` is the full set of projects
 * (id → display name); a project node is emitted for every entry — including empty ones, so a
 * newly-created project shows immediately. Conversations whose project id is not in the map (loose
 * or orphaned) fall into `recent`.
 *
 * When `includeEmptyProjects` is false (e.g. while searching, where `conversations` is already the
 * filtered set), projects with no matching conversations are dropped so only projects that contain a
 * match are shown.
 */
export function groupConversations(
    conversations: readonly ConversationResponseModel[],
    projectNames: ReadonlyMap<string, string>,
    options: { includeEmptyProjects?: boolean } = {},
): UaiSidebarModel {
    const { includeEmptyProjects = true } = options;
    const pinned = conversations.filter((c) => c.isPinned).sort(byActivityDesc);
    const unpinned = conversations.filter((c) => !c.isPinned);

    // Bucket unpinned conversations by known project; everything else is "recent".
    const byProject = new Map<string, ConversationResponseModel[]>();
    const recent: ConversationResponseModel[] = [];
    for (const c of unpinned) {
        if (c.projectId && projectNames.has(c.projectId)) {
            const list = byProject.get(c.projectId) ?? [];
            list.push(c);
            byProject.set(c.projectId, list);
        } else {
            recent.push(c);
        }
    }

    // One node per project (empty included), most-recently-active first, empty ones last (by name).
    let projects: UaiSidebarProject[] = [...projectNames.entries()].map(([projectId, name]) => ({
        projectId,
        name,
        conversations: (byProject.get(projectId) ?? []).sort(byActivityDesc),
    }));
    if (!includeEmptyProjects) {
        projects = projects.filter((p) => p.conversations.length > 0);
    }
    projects.sort((a, b) => {
        const ta = a.conversations.length ? activityTime(a.conversations[0]) : Number.NEGATIVE_INFINITY;
        const tb = b.conversations.length ? activityTime(b.conversations[0]) : Number.NEGATIVE_INFINITY;
        return tb !== ta ? tb - ta : a.name.localeCompare(b.name);
    });

    recent.sort(byActivityDesc);

    return {
        pinned,
        projects,
        recent,
        isEmpty: pinned.length === 0 && projects.length === 0 && recent.length === 0,
    };
}

/**
 * Shapes archived conversations for the sidebar's Archived (recycle-bin) node: keeps only the archived
 * ones, orders them most-recently-active first (a flat list — the recycle-bin model deliberately drops
 * project grouping), and resolves each one's project display name for its chip. `conversations` may be
 * the raw fetched set; non-archived entries are filtered out here so callers don't have to.
 */
export function buildArchivedList(
    conversations: readonly ConversationResponseModel[],
    projectNames: ReadonlyMap<string, string>,
): UaiArchivedConversation[] {
    return conversations
        .filter((c) => c.isArchived)
        .sort(byActivityDesc)
        .map((conversation) => ({
            conversation,
            projectName: conversation.projectId ? projectNames.get(conversation.projectId) : undefined,
        }));
}
