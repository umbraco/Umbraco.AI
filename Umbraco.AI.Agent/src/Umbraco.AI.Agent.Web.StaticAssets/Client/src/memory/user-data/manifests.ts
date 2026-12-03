import type { ManifestUaiUserDataEraseItem } from "@umbraco-ai/core";

// Listed before core's personal contexts item (weight 100) in the erase AI data dialog.
const eraseItems: Array<ManifestUaiUserDataEraseItem> = [
    {
        type: "uaiUserDataEraseItem",
        alias: "Uai.UserDataEraseItem.AgentMemory",
        name: "Agent Memories Erase Item",
        weight: 50,
        meta: {
            label: "#uaiMemory_eraseItem",
            note: "#uaiMemory_eraseItemNote",
        },
    },
];

export const memoryUserDataManifests = [...eraseItems];
