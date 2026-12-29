import { UAI_SHARE_ENTITY_TYPE } from "../constants.js";
import { UaiShareCondition, UAI_SHARE_CONDITION, type UaiShareMatch } from "./share.condition.js";

const forShare = { forEntityTypes: [UAI_SHARE_ENTITY_TYPE] };

const shareCondition = (match: UaiShareMatch) => ({ alias: UAI_SHARE_CONDITION, match });

/** The buttons on a "Shared with" row. The list renders whatever applies, so more can be added this way. */
export const shareManifests: UmbExtensionManifest[] = [
    {
        type: "condition",
        alias: UAI_SHARE_CONDITION,
        name: "Share Condition",
        api: UaiShareCondition,
    },
    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.EntityAction.Share.MakeOwner",
        name: "Make Owner Share Entity Action",
        weight: 200,
        api: () => import("./entity-actions/make-owner.action.js"),
        ...forShare,
        meta: { icon: "icon-crown", label: "#uaiCopilotWorkspace_shareMakeOwner" },
        conditions: [shareCondition("handOver"), shareCondition("collaborative")],
    },
    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.EntityAction.Share.Remove",
        name: "Remove Share Entity Action",
        weight: 100,
        api: () => import("./entity-actions/remove-share.action.js"),
        ...forShare,
        meta: { icon: "icon-trash", label: "#general_remove" },
        conditions: [shareCondition("owner")],
    },
];
