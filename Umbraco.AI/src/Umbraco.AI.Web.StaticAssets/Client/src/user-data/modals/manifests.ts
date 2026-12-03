export const manifests: UmbExtensionManifest[] = [
    {
        type: "modal",
        alias: "Uai.Modal.EraseUserAiData",
        name: "Erase User AI Data Modal",
        element: () => import("./erase-user-ai-data/erase-user-ai-data-modal.element.js"),
    },
];
