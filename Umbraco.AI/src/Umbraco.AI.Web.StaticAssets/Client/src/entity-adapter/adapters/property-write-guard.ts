/**
 * Property write guard check shared by the document and block adapters.
 *
 * The workspace's `propertyWriteGuard` is what makes a field read-only in the backoffice. Rules on it
 * come from Umbraco itself, for example "You do not have permission to edit shared (invariant) properties
 * on this content." when the user's group lacks the invariant-for-variant permission. Asking it before
 * staging a value keeps AI writes in line with what the editor sees.
 *
 * The editor makes a property read-only in two ways, and both are mirrored here:
 * - `propertyWriteGuard`: per property and variant (for example the shared-field rule).
 * - `readOnlyGuard`: per dataset variant (for example a language the user can't edit). Its rules are
 *   inverted: a rule with `permitted: true` means "read-only".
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

interface ReadOnlyRuleLike {
    message?: string;
    permitted?: boolean;
    variantId?: { culture: string | null; segment?: string | null };
}

/** The part of UmbReadOnlyVariantGuardManager this check uses. */
export interface ReadOnlyGuardLike {
    getIsPermittedForVariant(variantId: UmbVariantId): boolean;
    getRules?(): ReadOnlyRuleLike[];
}

/** The guards a workspace may expose. Either can be missing. */
export interface WorkspaceGuards {
    propertyWriteGuard?: PropertyWriteGuardLike;
    readOnlyGuard?: ReadOnlyGuardLike;
}

/** The culture and segment a value is being written to. */
export interface WriteTarget {
    culture?: string | null;
    segment?: string | null;
}

/**
 * Returns why the workspace refuses to write the property, or undefined when the write is permitted.
 * `datasetVariantId` is the variant the editor is showing; the property variant is built from the
 * write target (narrowed by what the property varies by), because that is where the value lands.
 * A workspace without a guard permits everything.
 */
export function getPropertyWriteRefusal(
    guards: WorkspaceGuards,
    property: GuardedPropertyType,
    datasetVariantId: UmbVariantId,
    target: WriteTarget,
): string | undefined {
    // Same shape the backoffice property element builds: a property only takes the culture or
    // segment it varies by.
    const propertyVariantId = new UmbVariantId(
        property.variesByCulture ? (target.culture ?? null) : null,
        property.variesBySegment ? (target.segment ?? null) : null,
    );
    const propertyType = { unique: property.unique ?? property.alias };

    return (
        getReadOnlyRefusal(guards.readOnlyGuard, [datasetVariantId, propertyVariantId]) ??
        getPropertyGuardRefusal(guards.propertyWriteGuard, propertyType, propertyVariantId, datasetVariantId)
    );
}

function getPropertyGuardRefusal(
    guard: PropertyWriteGuardLike | undefined,
    propertyType: { unique: string },
    propertyVariantId: UmbVariantId,
    datasetVariantId: UmbVariantId,
): string | undefined {
    if (typeof guard?.getIsPermittedForVariantAndProperty !== "function") return undefined;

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

/** The editor shows the dataset read-only when any of the variants is read-only for the user. */
function getReadOnlyRefusal(guard: ReadOnlyGuardLike | undefined, variantIds: UmbVariantId[]): string | undefined {
    if (typeof guard?.getIsPermittedForVariant !== "function") return undefined;

    const readOnlyVariant = variantIds.find((v) => guard.getIsPermittedForVariant(v));
    if (!readOnlyVariant) return undefined;

    const rule = guard
        .getRules?.()
        .find(
            (r) =>
                r.permitted === true &&
                r.message &&
                (r.variantId === undefined ||
                    (r.variantId.culture === readOnlyVariant.culture &&
                        (r.variantId.segment ?? null) === readOnlyVariant.segment)),
        );
    return rule?.message ?? WRITE_REFUSED_FALLBACK;
}
