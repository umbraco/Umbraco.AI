import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { UaiMemoryModel } from "../../types.js";

export interface UaiEditMemoryModalData {
    memory: UaiMemoryModel;
    /** Where the memory lives, e.g. "the Spring rebrand project". Left out of the "Saved by" line when empty. */
    location?: string;
}

export interface UaiEditMemoryModalValue {
    /** The memory as the server saved it. */
    memory: UaiMemoryModel;
}

export const UAI_EDIT_MEMORY_MODAL = new UmbModalToken<UaiEditMemoryModalData, UaiEditMemoryModalValue>(
    "Uai.Modal.Memory.Edit",
    { modal: { type: "dialog", size: "small" } },
);
