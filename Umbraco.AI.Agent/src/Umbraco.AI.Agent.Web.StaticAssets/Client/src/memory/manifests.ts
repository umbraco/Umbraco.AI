import type { ManifestUaiSettingsPanel } from "@umbraco-ai/core";
import { memoryModalManifests } from "./modals/manifests.js";

const settingsPanels: Array<ManifestUaiSettingsPanel> = [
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

export const memoryManifests = [...settingsPanels, ...memoryModalManifests];
