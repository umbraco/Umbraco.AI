/** Fired after a memory was edited. `detail` is the saved memory. */
export const UAI_MEMORY_UPDATED_EVENT = "uai-memory-updated";
/**
 * Fired when Keep on a held row failed. `detail` is `{ memory, error }`; the row stays held. Cancelable: the
 * list shows a general toast unless the owner calls `preventDefault()` and tells the user itself.
 */
export const UAI_MEMORY_KEEP_FAILED_EVENT = "uai-memory-keep-failed";
/** Fired after a memory was deleted. `detail` is its id. */
export const UAI_MEMORY_DELETED_EVENT = "uai-memory-deleted";
/** Fired after the edit dialog moved a memory to another place. `detail` is the moved memory; the list drops the row. */
export const UAI_MEMORY_MOVED_EVENT = "uai-memory-moved";
/**
 * Fired on `window` when a chat's memory note saw a memory saved, forgotten, moved, kept, discarded or undone,
 * so screens that list memories outside the chat (a shared chat's side panel) can load them again. No detail.
 */
export const UAI_MEMORY_CHANGED_EVENT = "uai-memory-changed";
