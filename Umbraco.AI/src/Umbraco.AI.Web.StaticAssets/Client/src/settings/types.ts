import type { UaiDisclosureNoticeMode } from "../disclosure/types.js";

/**
 * Model for AI settings.
 */
export interface UaiSettingsModel {
    defaultChatProfileId: string | null;
    defaultEmbeddingProfileId: string | null;
    defaultSpeechToTextProfileId: string | null;
    defaultImageGenerationProfileId: string | null;
    defaultDecisionProfileId: string | null;
    defaultExtractionProfileId: string | null;
    classifierChatProfileId: string | null;
    disclosureNoticeMode: UaiDisclosureNoticeMode;
    /** Site-wide switch for users' personal context. */
    personalContextEnabled: boolean;
    /** Values of settings registered by add-ons, by key. */
    additional: Record<string, unknown>;
}
