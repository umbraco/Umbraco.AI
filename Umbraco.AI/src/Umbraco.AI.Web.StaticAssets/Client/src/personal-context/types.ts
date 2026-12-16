import type { UaiContextResourceModel } from "../context/types.js";

/**
 * What the user saved: the AI Contexts they picked and their own resources.
 */
export interface UaiPersonalContextSetModel {
    contextIds: string[];
    resources: UaiContextResourceModel[];
}

/**
 * The personal context as the server returns it, with the site-wide switch alongside.
 */
export interface UaiPersonalContextModel extends UaiPersonalContextSetModel {
    /** False when an admin turned personal context off for the site. Stored data is kept. */
    personalContextEnabled: boolean;
}
