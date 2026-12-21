import type { ManifestElement } from "@umbraco-cms/backoffice/extension-api";
import type { UmbControllerHostElement } from "@umbraco-cms/backoffice/controller-api";

/**
 * Extension type alias for settings panels.
 */
export const UAI_SETTINGS_PANEL_EXTENSION_TYPE = "uaiSettingsPanel";

/**
 * Manifest for a panel (box) added to the AI Settings screen.
 *
 * Panels show after the built-in boxes, ordered by `weight`. The panel element consumes
 * `UAI_SETTINGS_WORKSPACE_CONTEXT` and reads and writes its values with `getAdditionalValue`
 * and `setAdditionalValue`, so the screen's one Save button saves them too.
 */
export interface ManifestUaiSettingsPanel extends ManifestElement<UmbControllerHostElement> {
    type: "uaiSettingsPanel";
    meta: {
        /** Headline of the box the panel is shown in */
        headline: string;
    };
}

declare global {
    interface UmbExtensionManifestMap {
        uaiSettingsPanel: ManifestUaiSettingsPanel;
    }
}
