import type { ManifestElement } from "@umbraco-cms/backoffice/extension-api";
import type { UmbControllerHostElement } from "@umbraco-cms/backoffice/controller-api";

/**
 * Extension type alias for rows in the "Your AI" box of the user profile.
 */
export const UAI_USER_PROFILE_PROPERTY_EXTENSION_TYPE = "uaiUserProfileProperty";

/**
 * Manifest for a row added to the "Your AI" box of the user profile.
 *
 * Rows show after the built-in Contexts and Resources rows, ordered by `weight`. The element
 * is the row's editor (a toggle, say); the label and description come from `meta`.
 */
export interface ManifestUaiUserProfileProperty extends ManifestElement<UmbControllerHostElement> {
    type: "uaiUserProfileProperty";
    meta: {
        /** Row label. A plain string or a `#section_key` localization key. */
        label: string;
        /** Optional row description. A plain string or a `#section_key` localization key. */
        description?: string;
    };
}

declare global {
    interface UmbExtensionManifestMap {
        uaiUserProfileProperty: ManifestUaiUserProfileProperty;
    }
}
