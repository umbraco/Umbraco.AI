import type {
    AttributedResourceResponseModel,
    ContextAttributionResponseModel,
    ContextResourceModel,
} from "../api/types.gen.js";
import { uaiSameKey } from "../hub/hub.types.js";

/** A resource as the workspace holds it: the request shape, plus who attached it when the server said. */
export type UaiAttachedResource = ContextResourceModel &
    Pick<AttributedResourceResponseModel, "addedByUserKey" | "addedByName">;

/** The contexts and resources of a chat or a project. */
export interface UaiAttachments {
    contextIds: string[];
    resources: UaiAttachedResource[];
    /** Only for contexts whose contributor is recorded; the rest are the owner's. */
    contextAttributions?: ContextAttributionResponseModel[];
}

/** `access` is undefined for something not saved yet, which is its creator's. */
export function uaiCanAddAttachments(access: string | undefined): boolean {
    return access === undefined || access === "Owner" || access === "Collaborator";
}

/**
 * Whether the user may remove, or change, an attached item: the server's rule, repeated here so the screen
 * doesn't offer what it refuses. An item with no contributor is the owner's.
 */
export function uaiCanRemoveAttachment(
    access: string | undefined,
    addedByUserKey: string | null | undefined,
    currentUserKey: string | undefined,
): boolean {
    if (access === undefined || access === "Owner") return true;
    return access === "Collaborator" && uaiSameKey(addedByUserKey, currentUserKey);
}

/**
 * Who to name for an attached item. An item with nobody recorded is the owner's.
 *
 * @returns Undefined when there is no name to give.
 */
export function uaiAttachmentAddedBy(
    added: { userKey?: string | null; name?: string | null },
    owner: { isCurrentUser: boolean; name?: string },
    currentUserKey: string | undefined,
): { you: true } | { you: false; name: string } | undefined {
    const isYou = added.userKey ? uaiSameKey(added.userKey, currentUserKey) : owner.isCurrentUser;
    if (isYou) return { you: true };
    const name = added.userKey ? added.name : owner.name;
    return name ? { you: false, name } : undefined;
}

/** The request shape of a resource: who attached it is the server's to say. */
export function uaiToResourceRequest(resource: UaiAttachedResource): ContextResourceModel {
    const { addedByUserKey: _key, addedByName: _name, ...request } = resource;
    return request;
}

/** Marks contexts that weren't attached before as the user's own, until the server says so. */
export function uaiStampContexts(
    before: UaiAttachments,
    contextIds: string[],
    userKey: string | undefined,
): ContextAttributionResponseModel[] {
    const kept = (before.contextAttributions ?? []).filter((a) => contextIds.includes(a.contextId));
    if (!userKey) return kept;
    const added = contextIds.filter((id) => !before.contextIds.includes(id));
    return [...kept, ...added.map((contextId) => ({ contextId, addedByUserKey: userKey, addedByName: "" }))];
}

/** Like {@link uaiStampContexts}, for resources. */
export function uaiStampResources(
    before: UaiAttachments,
    resources: UaiAttachedResource[],
    userKey: string | undefined,
): UaiAttachedResource[] {
    const known = new Set(before.resources.map((r) => r.id));
    return resources.map((r) => (known.has(r.id) || !userKey ? r : { ...r, addedByUserKey: userKey }));
}

const contentOf = (resource: UaiAttachedResource) => JSON.stringify(uaiToResourceRequest(resource));

export function uaiSameAttachments(a: UaiAttachments, b: UaiAttachments): boolean {
    return (
        JSON.stringify(a.contextIds) === JSON.stringify(b.contextIds) &&
        a.resources.length === b.resources.length &&
        a.resources.every((r, i) => contentOf(r) === contentOf(b.resources[i]))
    );
}

/**
 * Applies what the user changed, from `before` to `edited`, to what the server holds now, so saving a copy
 * read a while ago doesn't undo what other people attached or removed since. Also keeps who attached what;
 * strip that with {@link uaiToResourceRequest} before sending.
 */
export function uaiMergeAttachments(
    before: UaiAttachments,
    edited: UaiAttachments,
    server: UaiAttachments,
): Required<UaiAttachments> {
    const contextIds = [
        ...server.contextIds.filter((id) => !before.contextIds.includes(id) || edited.contextIds.includes(id)),
        ...edited.contextIds.filter((id) => !before.contextIds.includes(id) && !server.contextIds.includes(id)),
    ];

    const beforeById = new Map(before.resources.map((r) => [r.id, r]));
    const editedById = new Map(edited.resources.map((r) => [r.id, r]));
    const kept = server.resources
        .filter((r) => !beforeById.has(r.id) || editedById.has(r.id))
        .map((r) => {
            const was = beforeById.get(r.id);
            const now = editedById.get(r.id);
            // The place in the list stays the server's: the user can't reorder.
            return was && now && contentOf(was) !== contentOf(now) ? { ...now, sortOrder: r.sortOrder } : r;
        });
    const end = Math.max(-1, ...kept.map((r) => r.sortOrder)) + 1;
    const added = edited.resources.filter((r) => !beforeById.has(r.id)).map((r, i) => ({ ...r, sortOrder: end + i }));

    const attributionOf = (id: string) =>
        server.contextAttributions?.find((a) => a.contextId === id) ??
        edited.contextAttributions?.find((a) => a.contextId === id);
    const contextAttributions = contextIds.flatMap((id) => attributionOf(id) ?? []);

    return { contextIds, contextAttributions, resources: [...kept, ...added] };
}
