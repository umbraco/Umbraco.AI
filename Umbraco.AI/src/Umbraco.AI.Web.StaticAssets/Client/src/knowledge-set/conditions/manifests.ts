import { UAI_KNOWLEDGE_SETS_INSTALLED_CONDITION_ALIAS } from "../constants.js";

export const knowledgeSetConditionManifests: Array<UmbExtensionManifest> = [
    {
        type: "condition",
        name: "AI Knowledge Sets Installed Condition",
        alias: UAI_KNOWLEDGE_SETS_INSTALLED_CONDITION_ALIAS,
        api: () => import("./knowledge-sets-installed.condition.js"),
    },
];
