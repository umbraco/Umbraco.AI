import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";

export default {
    uaiChat: {
        // HITL Approval element defaults
        approvalDefaultTitle: "Approval Required",
        approvalDefaultMessage: "Do you want to proceed with this action?",
        approvalApprove: "Approve",
        approvalDeny: "Deny",
        approvalSubmit: "Submit",
        approvalCancel: "Cancel",
        approvalInputPlaceholder: "Enter your response...",
        approvalConfirmPhraseLabel: "Type <strong>'%0%'</strong> to confirm",
        // Plain-text twin of approvalConfirmPhraseLabel for the input's accessible name -- a screen
        // reader shouldn't hear literal "<strong>" tag text.
        approvalConfirmPhraseLabelPlain: "Type '%0%' to confirm",
        // Button shown in place of an image from another site, until the user chooses to load it.
        showImageFrom: "Show image from %0%",
    },
    // The notes the agent's remember and forget tools leave in the chat. Generic buttons use the CMS terms
    // (buttons_undo, general_discard); the memory text itself is never passed through localization.
    uaiMemoryNote: {
        working: "Updating memory...",
        failed: "The memory couldn't be updated.",
        savedTo: (layer: string) => `Saved to ${layer}:`,
        learned: "Learned:",
        updated: (layer: string) => `Updated ${layer}:`,
        movedTo: (layer: string) => `Moved to ${layer}:`,
        held: "Held for you to check:",
        notSaved: "Not saved:",
        removed: "Removed:",
        discarded: "Discarded:",
        forgot: "Forgot:",
        restored: "Restored:",
        notFound: "Couldn't find a memory to forget.",
        until: (date: string) => `until ${date}`,
        merged: (count: number) => `merged ${count}`,
        moveTo: (layer: string) => `Move to ${layer}`,
        keep: "Keep",
        layerUser: "About you",
        layerUserAgent: "You + this agent",
        layerProject: "project memory",
        layerConversation: "this chat's memory",
        layerOther: "memory",
        holdEchoesContent: "This looks like it came from the page, not from you.",
        holdInstructionLike: "This reads like an instruction to the agent.",
        holdSharedAfterContent: "This would be shared, and the agent read other content first.",
        holdPersonalInShared: "This is about a person, and everyone in this space would see it.",
        reasonSecret: "That looks like a password or a secret.",
        actionFailed: "That didn't work. Try again.",
    },
} as UmbLocalizationDictionary;
