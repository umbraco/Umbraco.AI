import type { UaiEditableModelSchemaModel } from "../core/types.js";
import type { UaiContextResourceInjectionMode } from "../context/types.js";

/**
 * ContextResourceType item model for UI consumption.
 * Lightweight model for lists and selection.
 * Maps from API's ContextResourceTypeItemResponseModel.
 */
export interface UaiContextResourceTypeItemModel {
    id: string;
    name: string;
    description?: string | null;
    icon?: string | null;
    /** Injection mode a new resource of this type starts with. */
    defaultInjectionMode: UaiContextResourceInjectionMode;
    settingsSchema?: UaiEditableModelSchemaModel | null;
}

/**
 * ContextResourceType detail model for UI consumption.
 * Maps from API's ContextResourceTypeResponseModel.
 * Includes full contextResourceType information with settings schema.
 */
export interface UaiContextResourceTypeDetailModel {
    id: string;
    name: string;
    description?: string | null;
    icon?: string | null;
    /** Injection mode a new resource of this type starts with. */
    defaultInjectionMode: UaiContextResourceInjectionMode;
    settingsSchema?: UaiEditableModelSchemaModel | null;
}
