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

export type UaiContextResourceMeasurementStatus =
    | "ok"
    | "empty"
    | "unsupported"
    | "unavailable"
    | "tooLarge"
    | "failed";

/**
 * How much text a resource gives the AI, as measured by the server.
 * Maps from API's ContextResourceMeasurementResponseModel.
 */
export interface UaiContextResourceMeasurementModel {
    status: UaiContextResourceMeasurementStatus;
    characters: number | null;
    words: number | null;
    /** Human-readable line from the server, for example the file name and page count. */
    detail: string | null;
    alwaysLimitCharacters: number;
}
