import type { UmbEntityModel } from "@umbraco-cms/backoffice/entity";
import type { UaiUserGroupPermissionsMap } from "./user-group-permissions.js";

// ── Agent type discriminator ────────────────────────────────────────────

export type UaiAgentType = "standard" | "orchestrated";

// ── Scope ───────────────────────────────────────────────────────────────

/**
 * Rule for agent scope filtering.
 * All non-null/non-empty properties use AND logic between them.
 * Values within each array use OR logic.
 */
export interface UaiAgentScopeRule {
    sections?: string[] | null;
    entityTypes?: string[] | null;
}

/**
 * Defines where an agent is available using allow and deny rules.
 */
export interface UaiAgentScope {
    allowRules: UaiAgentScopeRule[];
    denyRules: UaiAgentScopeRule[];
}

// ── Starter prompts ─────────────────────────────────────────────────────

/**
 * A single starter prompt shown as a clickable chip in an empty chat, authored on the agent.
 *
 * Kept as an object rather than a bare string so an optional `label` can be added later with no
 * data migration.
 */
export interface UaiStarterPrompt {
    prompt: string;
}

// ── Polymorphic config ──────────────────────────────────────────────────

export interface UaiStandardAgentConfig {
    $type: "standard";
    contextIds: string[];
    knowledgeSetIds: string[];
    instructions: string | null;
    allowedToolIds: string[];
    allowedToolScopeIds: string[];
    outputSchema: Record<string, unknown> | null;
    userGroupPermissions: UaiUserGroupPermissionsMap;
}

export interface UaiOrchestratedAgentConfig {
    $type: "orchestrated";
    workflowId: string | null;
    settings: unknown | null;
}

export type UaiAgentConfig = UaiStandardAgentConfig | UaiOrchestratedAgentConfig;

// ── Type guards ─────────────────────────────────────────────────────────

export function isStandardConfig(config: UaiAgentConfig | null | undefined): config is UaiStandardAgentConfig {
    return config?.$type === "standard";
}

export function isOrchestratedConfig(config: UaiAgentConfig | null | undefined): config is UaiOrchestratedAgentConfig {
    return config?.$type === "orchestrated";
}

export function isStandardAgent(model: { agentType: UaiAgentType }): boolean {
    return model.agentType === "standard";
}

export function isOrchestratedAgent(model: { agentType: UaiAgentType }): boolean {
    return model.agentType === "orchestrated";
}

// ── Workflow types ──────────────────────────────────────────────────────

/**
 * Represents a registered workflow available for orchestrated agents.
 */
export interface UaiWorkflowItem {
    id: string;
    name: string;
    description: string | null;
    settingsSchema: unknown | null;
}

// ── Template types ──────────────────────────────────────────────────────

/**
 * Whether an agent is linked to a template: `none` (not linked), `linked` (template installed) or
 * `missing` (template not installed, so the agent can't run).
 */
export type UaiAgentTemplateStatus = "none" | "linked" | "missing";

/**
 * An installed agent template that agents can be created from.
 */
export interface UaiAgentTemplateItem {
    id: string;
    name: string;
    description: string | null;
    icon: string | null;
    /** The surfaces an agent created from the template starts on. */
    defaultSurfaceIds: string[];
    /** Problems found with the template, such as tools that aren't installed. It can still be used. */
    warnings: string[];
}

/**
 * The values a linked agent gets from its template, shown locked in the editor. They're combined with
 * the agent's own values when it runs: the agent's own fields hold only what the site adds.
 */
export interface UaiAgentTemplateValues {
    id: string;
    name: string;
    description: string | null;
    icon: string | null;
    instructions: string;
    toolIds: string[];
    toolScopeIds: string[];
    knowledgeSetIds: string[];
    starterPrompts: UaiStarterPrompt[];
    outputSchema: Record<string, unknown> | null;
}

// ── Detail and item models ──────────────────────────────────────────────

/**
 * Detail model for workspace editing.
 */
export interface UaiAgentDetailModel extends UmbEntityModel {
    unique: string;
    entityType: string;
    alias: string;
    name: string;
    description: string | null;
    agentType: UaiAgentType;
    profileId: string | null;
    surfaceIds: string[];
    /** User groups that can use the agent. Empty means every backoffice user can. */
    allowedUserGroupIds: string[];
    scope: UaiAgentScope | null;
    config: UaiAgentConfig;
    guardrailIds: string[];
    starterPrompts: UaiStarterPrompt[];
    /** The template the agent is linked to. Set on create only. */
    templateId: string | null;
    templateStatus: UaiAgentTemplateStatus;
    /** The template's own values, for locked display. Null when not linked or the template is missing. */
    template: UaiAgentTemplateValues | null;
    isActive: boolean;
    dateCreated: string | null;
    dateModified: string | null;
    version: number;
}

/**
 * Collection item model (lighter weight for lists).
 */
export interface UaiAgentItemModel extends UmbEntityModel {
    unique: string;
    entityType: string;
    alias: string;
    name: string;
    description: string | null;
    agentType: UaiAgentType;
    profileId: string | null;
    surfaceIds: string[];
    scope: UaiAgentScope | null;
    guardrailIds: string[];
    starterPrompts: UaiStarterPrompt[];
    templateStatus: UaiAgentTemplateStatus;
    isActive: boolean;
    dateCreated: string | null;
    dateModified: string | null;
}
