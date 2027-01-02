import { uaiSameKey } from "../../hub/hub.types.js";
import type { UaiShare } from "../share.entity.js";

/** `member`: leaving just takes their access. `handOver`: an owner picks a new owner first. */
export type UaiLeaveMode = "member" | "handOver";

interface ChatAccess {
    access?: string;
    isStandingIn?: boolean;
    /** Null when the chat has no project, or the user has no access to it. */
    projectId?: string | null;
    isArchivedForEveryone?: boolean;
}

/** The people who can be handed ownership. Viewers can't. */
export function uaiCollaborators<T extends UaiShare>(shares: T[]): T[] {
    return shares.filter((share) => share.scopeMode === "Collaborative");
}

/** Whether the user picker lets this person be chosen as the new owner. */
export function uaiCanPickNewOwner(userKey: string, collaborators: UaiShare[]): boolean {
    return collaborators.some((share) => uaiSameKey(share.userKey, userKey));
}

/**
 * How the user can leave a chat, or undefined when they can't. Someone who reaches a chat through its project
 * leaves the project instead, its owner included.
 */
export function uaiChatLeaveKind(chat: ChatAccess, collaboratorCount: number): UaiLeaveMode | undefined {
    if (!chat.access || chat.projectId || chat.isStandingIn) return undefined;
    if (chat.access !== "Owner") return "member";
    return collaboratorCount > 0 ? "handOver" : undefined;
}

/** How the user can leave a project. An owner with nobody to hand it to can only delete it. */
export function uaiProjectLeaveKind(access: string, collaboratorCount: number): UaiLeaveMode | undefined {
    if (access !== "Owner") return "member";
    return collaboratorCount > 0 ? "handOver" : undefined;
}

/** False when none of a chat's actions would work for this user, so its menu would be empty. */
export function uaiHasConversationActions(chat: ChatAccess): boolean {
    // Anyone can pin and archive; on a chat archived for everyone, only the owner has anything to do, except leave.
    return chat.access === "Owner" || !chat.isArchivedForEveryone || !chat.projectId;
}

/**
 * A Viewer can't read a chat by its id, so for them the row's own copy is all there is. Anyone else is read
 * again.
 */
export function uaiViewerModel<T extends ChatAccess>(model?: T): T | undefined {
    return model?.access === "Viewer" ? model : undefined;
}
