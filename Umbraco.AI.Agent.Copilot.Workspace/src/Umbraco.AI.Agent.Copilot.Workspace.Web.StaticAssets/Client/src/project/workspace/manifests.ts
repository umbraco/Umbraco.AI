import { UmbSubmitWorkspaceAction, UMB_WORKSPACE_CONDITION_ALIAS } from "@umbraco-cms/backoffice/workspace";
import { UAI_PROJECT_MEMORY_VIEW_ALIAS, UAI_PROJECT_WORKSPACE_ALIAS } from "../../constants.js";

import { UAI_PROJECT_ACCESS_CONDITION } from "../../share/leave/leave.conditions.js";

const workspaceCondition = { alias: UMB_WORKSPACE_CONDITION_ALIAS, match: UAI_PROJECT_WORKSPACE_ALIAS };

/**
 * Project workspace extensions: the Details/Chats/Memory/Info tab views and the Save action. The workspace context
 * itself is provided by the editor element (the section shell routes to it), so there is no routable
 * `workspace` manifest — these are resolved by `<umb-workspace-editor alias="…">` and the workspace
 * condition against the provided context. (Project entity actions live in ../entity-actions/manifests.)
 */
export const projectWorkspaceManifests: UmbExtensionManifest[] = [
    {
        type: "workspaceView",
        alias: "Uai.CopilotWorkspace.Workspace.Project.View.Details",
        name: "Project Details Workspace View",
        js: () => import("./views/project-details-workspace-view.element.js"),
        weight: 200,
        meta: { label: "#uaiCopilotWorkspace_projectDetailsHeadline", pathname: "details", icon: "icon-settings" },
        conditions: [workspaceCondition],
    },
    {
        type: "workspaceView",
        alias: "Uai.CopilotWorkspace.Workspace.Project.View.Chats",
        name: "Project Chats Workspace View",
        js: () => import("./views/project-chats-workspace-view.element.js"),
        weight: 175,
        meta: { label: "#uaiCopilotWorkspace_projectChatsHeadline", pathname: "chats", icon: "icon-chat" },
        conditions: [workspaceCondition],
    },
    {
        type: "workspaceView",
        alias: UAI_PROJECT_MEMORY_VIEW_ALIAS,
        name: "Project Memory Workspace View",
        js: () => import("./views/project-memory-workspace-view.element.js"),
        weight: 150,
        meta: {
            label: "#uaiCopilotWorkspace_projectMemoryHeadline",
            pathname: "memory",
            icon: "icon-brain",
        },
        conditions: [workspaceCondition],
    },
    {
        type: "workspaceView",
        alias: "Uai.CopilotWorkspace.Workspace.Project.View.Info",
        name: "Project Info Workspace View",
        js: () => import("./views/project-info-workspace-view.element.js"),
        weight: 100,
        meta: { label: "#uaiCopilotWorkspace_projectInfoHeadline", pathname: "info", icon: "icon-info" },
        conditions: [workspaceCondition],
    },
    {
        type: "workspaceAction",
        kind: "default",
        alias: "Uai.CopilotWorkspace.WorkspaceAction.Project.Save",
        name: "Save Project Workspace Action",
        api: UmbSubmitWorkspaceAction,
        meta: { label: "#buttons_save", look: "primary", color: "positive" },
        // A viewer has nothing to save.
        conditions: [workspaceCondition, { alias: UAI_PROJECT_ACCESS_CONDITION, match: "writer" }],
    },
];
