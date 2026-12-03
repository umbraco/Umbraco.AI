import { UMB_SECTION_ALIAS_CONDITION_ALIAS } from "@umbraco-cms/backoffice/section";
import { UMB_USER_ENTITY_TYPE } from "@umbraco-cms/backoffice/user";
import { UAI_USER_DATA_ERASE_ITEM_PERSONAL_CONTEXT_ALIAS, UAI_USER_MANAGEMENT_SECTION_ALIAS } from "./constants.js";
import { manifests as modalManifests } from "./modals/manifests.js";

export const userDataManifests: Array<UmbExtensionManifest> = [
    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.EntityAction.User.EraseAiData",
        name: "Erase User AI Data Entity Action",
        // Lower than the CMS's own user actions (500 and up), so it sorts after them. The CMS Delete action has no weight, so it can show below this one.
        weight: 100,
        api: () => import("./entity-actions/erase-user-ai-data.action.js"),
        forEntityTypes: [UMB_USER_ENTITY_TYPE],
        meta: {
            icon: "icon-trash",
            label: "#uaiUserData_eraseAction",
        },
        // The server checks Users section access and permission on the user for every call.
        conditions: [{ alias: UMB_SECTION_ALIAS_CONDITION_ALIAS, match: UAI_USER_MANAGEMENT_SECTION_ALIAS }],
    },
    {
        type: "uaiUserDataEraseItem",
        alias: UAI_USER_DATA_ERASE_ITEM_PERSONAL_CONTEXT_ALIAS,
        name: "Personal Contexts and Resources Erase Item",
        weight: 100,
        meta: { label: "#uaiUserData_eraseItemPersonalContext" },
    },
    ...modalManifests,
];
