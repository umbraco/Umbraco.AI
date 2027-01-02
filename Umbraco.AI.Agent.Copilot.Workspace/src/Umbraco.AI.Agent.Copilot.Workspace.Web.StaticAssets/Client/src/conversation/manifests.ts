import {
    UAI_CONVERSATION_ENTITY_TYPE,
    UAI_CONVERSATION_SHARED_FLAG,
    UAI_PROJECT_ENTITY_TYPE,
    UAI_CONVERSATION_SHARED_WITH_ME_FLAG,
} from "../constants.js";
import {
    UaiConversationStateCondition,
    UAI_CONVERSATION_STATE_CONDITION,
    type UaiConversationStateMatch,
} from "./entity/conversation-state.conditions.js";
import { UAI_RENAME_CONVERSATION_MODAL_ALIAS } from "./modal/rename-conversation-modal.token.js";
import { UAI_PROJECT_PICKER_MODAL_ALIAS } from "./modal/project-picker-modal.token.js";
import { UAI_ARCHIVE_CONVERSATION_MODAL_ALIAS } from "./modal/archive-conversation-modal.token.js";
import { UAI_SHARE_PICKER_MODAL_ALIAS } from "./modal/share-picker-modal.token.js";
import { UAI_CONVERSATION_LEAVE_CONDITION } from "../share/leave/leave.conditions.js";

const forConversation = { forEntityTypes: [UAI_CONVERSATION_ENTITY_TYPE] };
// The shared signs go on project rows too.
const forSharedRows = { forEntityTypes: [UAI_CONVERSATION_ENTITY_TYPE, UAI_PROJECT_ENTITY_TYPE] };

/** A reference to the shared conversation-state condition, gating an action by the given flag/polarity. */
const stateCondition = (match: UaiConversationStateMatch) => ({ alias: UAI_CONVERSATION_STATE_CONDITION, match });

/**
 * Lazily resolves a named conversation entity-action class from the shared actions module, returning
 * the `{ api }` module-shape the manifest loader expects — so action code stays out of the manifest
 * bundle. The `keyof typeof import(...)` annotation keeps the class constructor types intact (no eager
 * import happens — it is a type-only reference).
 */
const action = (name: keyof typeof import("./entity-actions/conversation.actions.js")) => () =>
    import("./entity-actions/conversation.actions.js").then((m) => ({ api: m[name] }));

/**
 * Conversation entity extensions: the ⋯-menu entity actions rendered by each sidebar tree item
 * (pin/unpin, rename, move, archive/unarchive, delete), their pin/archive state conditions, the
 * "shared" entity-sign badge, and the rename/project-picker/share-picker/archive modals. The per-node
 * conversation context (provided by the tree item) drives the conditions.
 */
export const conversationManifests: UmbExtensionManifest[] = [
    {
        type: "modal",
        alias: UAI_RENAME_CONVERSATION_MODAL_ALIAS,
        name: "Rename Conversation Modal",
        element: () => import("./modal/rename-conversation-modal.element.js"),
    },
    {
        type: "modal",
        alias: UAI_PROJECT_PICKER_MODAL_ALIAS,
        name: "Project Picker Modal",
        element: () => import("./modal/project-picker-modal.element.js"),
    },
    {
        type: "modal",
        alias: UAI_ARCHIVE_CONVERSATION_MODAL_ALIAS,
        name: "Archive Conversation Modal",
        element: () => import("./modal/archive-conversation-modal.element.js"),
    },
    {
        type: "modal",
        alias: UAI_SHARE_PICKER_MODAL_ALIAS,
        name: "Share Picker Modal",
        element: () => import("./modal/share-picker-modal.element.js"),
    },

    {
        type: "condition",
        alias: UAI_CONVERSATION_STATE_CONDITION,
        name: "Conversation State Condition",
        api: UaiConversationStateCondition,
    },

    {
        type: "entitySign",
        kind: "icon",
        alias: "Uai.CopilotWorkspace.EntitySign.Conversation.IsShared",
        name: "Is Shared Conversation Entity Sign",
        weight: 1000,
        ...forSharedRows,
        forEntityFlags: [UAI_CONVERSATION_SHARED_FLAG],
        meta: {
            iconName: "icon-share",
            label: "#uaiCopilotWorkspace_sharedBadgeLabel",
            iconColorAlias: "blue",
        },
    },
    {
        type: "entitySign",
        kind: "icon",
        alias: "Uai.CopilotWorkspace.EntitySign.SharedWithMe",
        name: "Shared With Me Entity Sign",
        weight: 1000,
        ...forSharedRows,
        forEntityFlags: [UAI_CONVERSATION_SHARED_WITH_ME_FLAG],
        api: () => import("./shared-with-me-sign.api.js"),
        // The static meta.label is unused once the api's reactive `label` observable resolves (the bundle
        // prefers `sign.api.label` over `meta.label` — see entity-sign-bundle.element.js's #gotProperties);
        // it only matters as a harmless fallback if the api fails to load.
        meta: {
            iconName: "icon-share",
            iconColorAlias: "blue",
            label: "",
        },
    },

    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.EntityAction.Conversation.Pin",
        name: "Pin Conversation Entity Action",
        weight: 600,
        api: action("UaiConversationPinAction"),
        ...forConversation,
        meta: { icon: "icon-pushpin", label: "#uaiCopilotWorkspace_actionPin" },
        conditions: [stateCondition("notPinned"), stateCondition("notArchived")],
    },
    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.EntityAction.Conversation.Unpin",
        name: "Unpin Conversation Entity Action",
        weight: 600,
        api: action("UaiConversationUnpinAction"),
        ...forConversation,
        meta: { icon: "icon-pushpin", label: "#uaiCopilotWorkspace_actionUnpin" },
        conditions: [stateCondition("pinned"), stateCondition("notArchived")],
    },
    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.EntityAction.Conversation.Rename",
        name: "Rename Conversation Entity Action",
        weight: 500,
        api: action("UaiConversationRenameAction"),
        ...forConversation,
        meta: { icon: "icon-edit", label: "#uaiCopilotWorkspace_actionRename" },
        conditions: [stateCondition("notArchived"), stateCondition("owner")],
    },
    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.EntityAction.Conversation.Move",
        name: "Move Conversation Entity Action",
        weight: 400,
        api: action("UaiConversationMoveAction"),
        ...forConversation,
        meta: { icon: "icon-enter", label: "#uaiCopilotWorkspace_actionMoveToProject" },
        conditions: [stateCondition("notArchived"), stateCondition("canMove")],
    },
    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.EntityAction.Conversation.Archive",
        name: "Archive Conversation Entity Action",
        weight: 300,
        api: action("UaiConversationArchiveAction"),
        ...forConversation,
        meta: { icon: "icon-box", label: "#uaiCopilotWorkspace_actionArchive" },
        conditions: [stateCondition("notArchived")],
    },
    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.EntityAction.Conversation.Unarchive",
        name: "Restore Conversation Entity Action",
        weight: 300,
        api: action("UaiConversationUnarchiveAction"),
        ...forConversation,
        meta: { icon: "icon-undo", label: "#uaiCopilotWorkspace_actionRestore" },
        conditions: [stateCondition("restorable")],
    },
    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.EntityAction.Conversation.Leave",
        name: "Leave Conversation Entity Action",
        weight: 150,
        api: () => import("./entity-actions/leave.action.js"),
        ...forConversation,
        meta: { icon: "icon-log-out", label: "#uaiCopilotWorkspace_actionLeave" },
        conditions: [{ alias: UAI_CONVERSATION_LEAVE_CONDITION }],
    },
    {
        type: "entityAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.EntityAction.Conversation.Delete",
        name: "Delete Conversation Entity Action",
        weight: 100,
        api: action("UaiConversationDeleteAction"),
        ...forConversation,
        meta: { icon: "icon-trash", label: "#uaiCopilotWorkspace_actionDelete" },
        conditions: [stateCondition("owner")],
    },
];
