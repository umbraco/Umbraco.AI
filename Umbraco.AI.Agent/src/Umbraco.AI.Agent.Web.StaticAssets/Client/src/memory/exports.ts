/**
 * Memory pieces other packages reuse (Copilot Workspace's project Memory tab).
 */
export { UaiMemoryRepository } from "./repository/memory.repository.js";
export {
    UAI_MEMORY_UPDATED_EVENT,
    UAI_MEMORY_DELETED_EVENT,
    UAI_MEMORY_KEEP_FAILED_EVENT,
    UAI_MEMORY_CHANGED_EVENT,
} from "./components/memory-list.events.js";
// Type only: the element registers through internal-components, so a consumer uses the <uai-memory-list> tag.
export type { UaiMemoryListElement } from "./components/memory-list.element.js";
export { UAI_EDIT_MEMORY_MODAL } from "./modals/edit-memory/edit-memory-modal.token.js";
export type { UaiEditMemoryModalData, UaiEditMemoryModalValue } from "./modals/edit-memory/edit-memory-modal.token.js";
export {
    escapeForLocalizedHtml,
    formatMemoryDate,
    formatMemoryExpiry,
    getProblemMessage,
    isMemoryLayerFull,
    isMemoryNotFound,
    memoryHoldReasonKey,
} from "./format.js";
export { UAI_MEMORY_MAX_LENGTH } from "./types.js";
export type {
    UaiMemoryModel,
    UaiMemoryGroupModel,
    UaiMemorySavedByModel,
    UaiMemoryUpdateModel,
    UaiMemoryMoveTargetModel,
} from "./types.js";
