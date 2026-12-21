import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";

export default {
    uaiPromptPermissions: {
        manageLabel: "Manage prompts",
        manageDescription: "Create, edit and delete prompts, and choose which user groups can use them",
    },
    uaiPrompt: {
        knowledgeSetsDescription: "Knowledge sets this prompt can look up when executing",
        deleteConfirm: "Are you sure you want to delete this prompt?",
        bulkDeleteConfirm: (count: number) => `Are you sure you want to delete ${count} prompt(s)?`,
        previewTitle: "Prompt Preview",
        emptyResult: "The AI returned an empty result. Try regenerating.",
        copiedToClipboard: "Value copied to clipboard",
        copyFailed: "Failed to copy to clipboard",
        selectionRequired: "Select some text first",
        // Personal context
        includePersonalContext: "Include Personal Context",
        includePersonalContextDescription:
            "Adds the user's own AI Contexts and resources from their profile. Leave off for prompts with a fixed output format.",
    },
    tiptapGroup: {
        ai: "AI",
    },
} as UmbLocalizationDictionary;
