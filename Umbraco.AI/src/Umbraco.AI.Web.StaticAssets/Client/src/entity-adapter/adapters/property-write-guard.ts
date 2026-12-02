/**
 * Property write guard check shared by the document and block adapters.
 *
 * The workspace's `propertyWriteGuard` is what makes a field read-only in the backoffice. Rules on it
 * come from Umbraco itself, for example "Shared properties can only be edited in the default language"
 * when `AllowEditInvariantFromNonDefault` is off. Asking it before staging a value keeps AI writes
 * in line with what the editor sees.
 */

import { UmbVariantId } from "@umbraco-cms/backoffice/variant";

/** Used when the guard refuses a write but no matching rule carries a message. */
export const WRITE_REFUSED_FALLBACK = "This property is read-only in the current editing context.";

/** The part of a property type the guard needs. */
export interface GuardedPropertyType {
    unique?: string;
    alias: string;
    variesByCulture?: boolean;
    variesBySegment?: boolean;
}

interface GuardRuleLike {
    message?: string;
    permitted?: boolean;
    variantId?: { culture: string | null };
    datasetVariantId?: { culture: string | null };
    propertyType?: { unique: string };
}

/** The part of UmbVariantPropertyGuardManager this check uses. */
export interface PropertyWriteGuardLike {
    getIsPermittedForVariantAndProperty(
        propertyVariantId: UmbVariantId,
        propertyType: { unique: string },
        datasetVariantId: UmbVariantId,
    ): boolean;
    getRules?(): GuardRuleLike[];
}

/**
 * Returns why the workspace refuses to write the property in the variant being edited, or undefined
 * when the write is permitted. A workspace without a guard permits everything.
 */
export function getPropertyWriteRefusal(
    guard: PropertyWriteGuardLike | undefined,
    property: GuardedPropertyType,
    datasetVariantId: UmbVariantId,
): string | undefined {
    if (typeof guard?.getIsPermittedForVariantAndProperty !== "function") return undefined;

    // Same shape the backoffice property element builds: a property only takes the culture or
    // segment of the dataset when it varies by it.
    const propertyVariantId = new UmbVariantId(
        property.variesByCulture ? datasetVariantId.culture : null,
        property.variesBySegment ? datasetVariantId.segment : null,
    );
    const propertyType = { unique: property.unique ?? property.alias };

    if (guard.getIsPermittedForVariantAndProperty(propertyVariantId, propertyType, datasetVariantId)) {
        return undefined;
    }

    // Use the denying rule's own message (the same text the editor shows) when there is one.
    const rule = guard
        .getRules?.()
        .find(
            (r) =>
                r.permitted === false &&
                r.message &&
                (r.variantId === undefined || r.variantId.culture === propertyVariantId.culture) &&
                (r.propertyType === undefined || r.propertyType.unique === propertyType.unique) &&
                (r.datasetVariantId === undefined || r.datasetVariantId.culture === datasetVariantId.culture),
        );
    return rule?.message ?? WRITE_REFUSED_FALLBACK;
}
