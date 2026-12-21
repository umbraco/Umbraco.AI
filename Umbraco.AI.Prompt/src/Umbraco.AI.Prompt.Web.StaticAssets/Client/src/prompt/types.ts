import type { UmbEntityModel } from "@umbraco-cms/backoffice/entity";
import type { UaiPromptScope } from "./property-actions/types.js";

/**
 * Detail model for workspace editing.
 */
export type UaiPromptDisplayMode = "PropertyAction" | "TipTapTool";

export interface UaiPromptDetailModel extends UmbEntityModel {
    unique: string;
    entityType: string;
    alias: string;
    name: string;
    description: string | null;
    instructions: string;
    profileId: string | null;
    contextIds: string[];
    knowledgeSetIds: string[];
    tags: string[];
    displayMode: UaiPromptDisplayMode;
    /** User groups that can use the prompt. Empty means every backoffice user can. */
    allowedUserGroupIds: string[];
    scope: UaiPromptScope | null;
    isActive: boolean;
    includeEntityContext: boolean;
    /** Adds the running user's own contexts and resources. Prompts default off. */
    includePersonalContext: boolean;
    optionCount: number;
    guardrailIds: string[];
    dateCreated: string | null;
    dateModified: string | null;
    version: number;
}

/**
 * Collection item model (lighter weight for lists).
 */
export interface UaiPromptItemModel extends UmbEntityModel {
    unique: string;
    entityType: string;
    alias: string;
    name: string;
    description: string | null;
    isActive: boolean;
    dateModified: string | null;
}
