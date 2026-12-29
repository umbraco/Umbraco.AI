/**
 * The Copilot Workspace backoffice section alias. Must match the backend section
 * (`CopilotWorkspaceConstants.Sections.CopilotWorkspace`) so a user granted the section
 * (see the AddCopilotWorkspaceSectionToAdminGroup migration) can see and enter it.
 */
export const UAI_COPILOT_WORKSPACE_SECTION_ALIAS = "Uai.Section.CopilotWorkspace";

/** URL path segment for the section. */
export const UAI_COPILOT_WORKSPACE_SECTION_PATHNAME = "copilot-workspace";

/** The management API OpenAPI document name (matches the backend `[MapToApi]`). */
export const UAI_COPILOT_WORKSPACE_API_NAME = "ai-copilot-workspace-management";

/**
 * Entity types for Copilot Workspace, `uai:`-namespaced to match the AI section convention
 * (`uai:context`, `uai:profile`, …). Used with `UaiEntityActionEvent` on the shared action event bus
 * so reactive repositories and their observers (e.g. the sidebar tree) update on create/update/delete
 * without a manual reload, and as `forEntityTypes` targets for the entity actions.
 */
export const UAI_PROJECT_ENTITY_TYPE = "uai:copilot-workspace-project";
export const UAI_CONVERSATION_ENTITY_TYPE = "uai:copilot-workspace-conversation";

/**
 * Entity type of one row in a "Shared with" list; `unique` is the person's user key, and the parent entity
 * context says what is shared. Register an entity action for it to add a row button.
 */
export const UAI_SHARE_ENTITY_TYPE = "uai:share";

/**
 * Entity flag alias for a conversation with at least one active share, used as both the `forEntityFlags`
 * target on the "is shared" entitySign manifest and the flag the sidebar tree item passes to
 * `<umb-entity-sign-bundle>` when `conversation.hasActiveShares` is true.
 */
export const UAI_CONVERSATION_SHARED_FLAG = "Uai.Conversation.IsShared";

/**
 * Entity flag alias for a "shared with me" row (i.e. a conversation owned by someone else), used as the
 * `forEntityFlags` target on that row's "shared by <owner>" entitySign manifest and the flag the
 * shared-with-me tree item passes to `<umb-entity-sign-bundle>`.
 */
export const UAI_CONVERSATION_SHARED_WITH_ME_FLAG = "Uai.Conversation.IsSharedWithMe";

/** Sidebar group menu aliases (each backs a sectionSidebarApp, mirroring the AI section's menus). */
export const UAI_PINNED_MENU_ALIAS = "Uai.CopilotWorkspace.Menu.Pinned";
export const UAI_PROJECTS_MENU_ALIAS = "Uai.CopilotWorkspace.Menu.Projects";
export const UAI_RECENT_MENU_ALIAS = "Uai.CopilotWorkspace.Menu.Recent";
export const UAI_SHARED_WITH_ME_MENU_ALIAS = "Uai.CopilotWorkspace.Menu.SharedWithMe";

/** Workspace alias for the project entity workspace (matches its manifests' condition + editor). */
export const UAI_PROJECT_WORKSPACE_ALIAS = "Uai.CopilotWorkspace.Workspace.Project";

/** The project workspace's Memory view. The tab badge is a hint on this alias. */
export const UAI_PROJECT_MEMORY_VIEW_ALIAS = "Uai.CopilotWorkspace.Workspace.Project.View.Memory";

/** The memory space type a project's memories live in. */
export const UAI_PROJECT_MEMORY_SPACE_TYPE = "project";

/** The memory space type a shared chat's memories live in. */
export const UAI_CONVERSATION_MEMORY_SPACE_TYPE = "conversation";
