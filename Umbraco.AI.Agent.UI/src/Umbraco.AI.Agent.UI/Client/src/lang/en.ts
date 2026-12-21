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
        heldForOwner: "A note is held for the owner to check.",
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
        layerUser: "personal memory",
        layerUserAgent: "agent memory",
        layerProject: "project memory",
        layerConversation: "this chat's memory",
        layerOther: "memory",
        reasonSecret: "That looks like a password or a secret.",
        reasonEmptyText: "The text was empty.",
        reasonTextTooLong: "The text was too long.",
        reasonFull: "This memory is full. Delete or edit a memory first.",
        reasonLessonInAboutYou: "Lessons can't go in personal memory.",
        reasonAboutYouNotAllowed: "Personal memory is off for you or this agent.",
        reasonNoSpace: "This chat has no memory.",
        reasonInvalidReplaces: "It tried to replace memories it can't change.",
        reasonCancelled: "The save was stopped.",
        reasonMemoryHeld: "A held memory can't change until it's kept.",
        actionFailed: "That didn't work. Try again.",
    },
} as UmbLocalizationDictionary;
