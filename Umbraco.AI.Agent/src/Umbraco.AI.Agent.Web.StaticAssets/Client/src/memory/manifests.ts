import type { ManifestUaiSettingsPanel, ManifestUaiUserProfileProperty } from "@umbraco-ai/core";
import type { ManifestUserProfileApp } from "@umbraco-cms/backoffice/current-user";
import { memoryModalManifests } from "./modals/manifests.js";
import { memoryUserDataManifests } from "./user-data/manifests.js";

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

// The personal switch is a row in core's "Your AI" box (its weight orders it after Contexts and Resources).
const userProfileProperties: Array<ManifestUaiUserProfileProperty> = [
    {
        type: "uaiUserProfileProperty",
        alias: "Uai.UserProfileProperty.MyMemorySwitch",
        name: "Personal Memory Switch",
        weight: 100,
        element: () => import("./user-profile-app/my-memory-switch.element.js"),
        meta: {
            label: "#uaiMemory_personalSwitchLabel",
            description: "#uaiMemory_personalSwitchDescription",
        },
    },
];

// Right after core's "Your AI" app (weight 20), below every CMS profile app (lowest is History, at 100).
const userProfileApps: Array<ManifestUserProfileApp> = [
    {
        type: "userProfileApp",
        alias: "Uai.UserProfileApp.MyMemory",
        name: "Your Memory User Profile App",
        weight: 10,
        element: () => import("./user-profile-app/my-memory-user-profile-app.element.js"),
        meta: {
            label: "#uaiMemory_myMemoryHeadline",
            pathname: "your-memory",
        },
    },
];

export const memoryManifests = [
    ...settingsPanels,
    ...userProfileProperties,
    ...userProfileApps,
    ...memoryModalManifests,
    ...memoryUserDataManifests,
];
