import type { ManifestBase } from "@umbraco-cms/backoffice/extension-api";

/**
 * Extension type alias for the items the "Erase AI memory and personal context" dialog lists.
 */
export const UAI_USER_DATA_ERASE_ITEM_EXTENSION_TYPE = "uaiUserDataEraseItem";

/**
 * Manifest for one kind of user data a package erases, listed in the erase dialog.
 *
 * Each package that stores user data registers one, so the dialog's wording matches what is
 * installed. Items show in `weight` order, lowest first.
 */
export interface ManifestUaiUserDataEraseItem extends ManifestBase {
    type: "uaiUserDataEraseItem";
    meta: {
        /** What gets erased, in lower case where it reads mid-sentence. A plain string or a `#section_key` localization key. */
        label: string;
        /**
         * An optional sentence the dialog shows before "This can't be undone", for what this item
         * leaves behind. A plain string or a `#section_key` localization key. Identical notes show once.
         */
        note?: string;
    };
}

declare global {
    interface UmbExtensionManifestMap {
        uaiUserDataEraseItem: ManifestUaiUserDataEraseItem;
    }
}
