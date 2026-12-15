import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { UaiMemoryModel, UaiMemoryMoveOption } from "../../types.js";

export interface UaiEditMemoryModalData {
    memory: UaiMemoryModel;
    /** Where the memory lives, e.g. "the Spring rebrand project". Left out of the "Saved by" line when empty. */
    location?: string;
    /** Who uses the memory now, e.g. "Every agent", shown first in the "Used by" field. */
    currentPlace?: string;
    /** Other places it can move to. The "Used by" field shows only when there are some. */
    moveOptions?: UaiMemoryMoveOption[];
}

export interface UaiEditMemoryModalValue {
    /** The memory as the server saved it. */
    memory: UaiMemoryModel;
    /** True when the memory moved to another place, so the owner can regroup it. */
    moved?: boolean;
}

export const UAI_EDIT_MEMORY_MODAL = new UmbModalToken<UaiEditMemoryModalData, UaiEditMemoryModalValue>(
    "Uai.Modal.Memory.Edit",
    { modal: { type: "dialog", size: "small" } },
);
