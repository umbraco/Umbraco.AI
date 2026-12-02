import type { ManifestUaiSettingsPanel } from "@umbraco-ai/core";

export const memoryManifests: Array<ManifestUaiSettingsPanel> = [
    {
        type: "uaiSettingsPanel",
        alias: "Uai.SettingsPanel.AgentMemory",
        name: "Agent Memory Settings Panel",
        // Core's built-in boxes come first; the panels are ordered by weight after them.
        weight: 100,
        element: () => import("./settings-panel/memory-settings-panel.element.js"),
        meta: { headline: "Agent Memory" },
    },
];
