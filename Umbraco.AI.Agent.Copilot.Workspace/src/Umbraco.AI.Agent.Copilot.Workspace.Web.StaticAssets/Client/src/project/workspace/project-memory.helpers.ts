import { isMemoryLayerFull, type UaiMemoryGroupModel, type UaiMemoryModel } from "@umbraco-ai/agent";

/** Whether a memory waits for its owner to keep or discard it. */
export const uaiIsHeld = (memory: UaiMemoryModel) => memory.status.toLowerCase() === "held";

/** Held memories first, otherwise in the order given (the server sends newest first). */
export function uaiSortHeldFirst(memories: UaiMemoryModel[]): UaiMemoryModel[] {
    return [...memories.filter(uaiIsHeld), ...memories.filter((m) => !uaiIsHeld(m))];
}

/** How many memories wait for the owner to keep or discard them: the number on the Memory tab. */
export function uaiCountHeld(memories: UaiMemoryModel[]): number {
    return memories.filter(uaiIsHeld).length;
}

/** The project's memories as the single, untitled group the shared list shows. */
export function uaiProjectMemoryGroups(memories: UaiMemoryModel[]): UaiMemoryGroupModel[] {
    return memories.length === 0 ? [] : [{ key: "project", headline: "", memories: uaiSortHeldFirst(memories) }];
}

/** The localization key for the toast after Keep failed: the full-project message, or a general one. */
export function uaiKeepFailedMessageKey(error: unknown): string {
    return isMemoryLayerFull(error)
        ? "uaiCopilotWorkspace_projectMemoryFull"
        : "uaiCopilotWorkspace_projectMemoryKeepFailed";
}

/** The list is read-only when the server says the user can't change any of the rows. */
export function uaiIsProjectMemoryReadOnly(memories: UaiMemoryModel[]): boolean {
    return memories.length > 0 && memories.every((m) => !m.canEdit);
}
