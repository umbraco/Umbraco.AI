import type { ManifestModal } from "@umbraco-cms/backoffice/modal";

export const memoryModalManifests: Array<ManifestModal> = [
    {
        type: "modal",
        alias: "Uai.Modal.Memory.Edit",
        name: "Edit Memory Modal",
        js: () => import("./edit-memory/edit-memory-modal.element.js"),
    },
];
