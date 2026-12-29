import {
    UaiConversationLeaveCondition,
    UaiProjectAccessCondition,
    UAI_CONVERSATION_LEAVE_CONDITION,
    UAI_PROJECT_ACCESS_CONDITION,
} from "./leave.conditions.js";
import { UAI_OWNER_LEAVE_MODAL_ALIAS } from "./owner-leave-modal.token.js";

export const leaveManifests: UmbExtensionManifest[] = [
    {
        type: "condition",
        alias: UAI_CONVERSATION_LEAVE_CONDITION,
        name: "Conversation Leave Condition",
        api: UaiConversationLeaveCondition,
    },
    {
        type: "condition",
        alias: UAI_PROJECT_ACCESS_CONDITION,
        name: "Project Access Condition",
        api: UaiProjectAccessCondition,
    },
    {
        type: "modal",
        alias: UAI_OWNER_LEAVE_MODAL_ALIAS,
        name: "Owner Leave Modal",
        element: () => import("./owner-leave-modal.element.js"),
    },
];
