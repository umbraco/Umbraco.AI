import type { ContextResourceModel } from "../types.js";
import { uaiSameKey } from "../../hub/hub.types.js";
import type {
    UaiConversationShareScopeMode,
    UaiShareRole,
    UaiSharePickerModalValue,
    UaiShareUpdates,
} from "./share-picker-modal.token.js";

/** Sharing defaults to a frozen snapshot (STORIES.md AC1) — the mode the dropdown opens with. */
export const UAI_DEFAULT_SHARE_SCOPE_MODE: UaiShareUpdates = "Snapshot";

/** The share scope a Role and Updates choice stands for. Without an Updates field a Viewer is Live. */
export function uaiShareScopeMode(
    role: UaiShareRole,
    updates: UaiShareUpdates,
    offersUpdates: boolean,
): UaiConversationShareScopeMode {
    if (role === "Collaborator") return "Collaborative";
    return offersUpdates ? updates : "Live";
}

/** The Role and Updates a scope mode stands for. No share, or an unknown mode, gives the defaults. */
export function uaiShareChoice(scopeMode: string | undefined): { role: UaiShareRole; updates: UaiShareUpdates } {
    if (scopeMode === "Collaborative") return { role: "Collaborator", updates: UAI_DEFAULT_SHARE_SCOPE_MODE };
    return { role: "Viewer", updates: scopeMode === "Live" ? "Live" : UAI_DEFAULT_SHARE_SCOPE_MODE };
}

/** Whether the user picker lets this person be chosen. */
export function uaiCanPickShareRecipient(userKey: string, excludedUserKeys: string[]): boolean {
    return !excludedUserKeys.some((excluded) => uaiSameKey(excluded, userKey));
}

/**
 * Whether the conversation has anything that would be exposed to the recipient beyond the chat text
 * itself — gates the share-picker modal's disclosure banner (ARCHITECTURE.md decision 2). Pulled out as
 * a pure function so both the modal's caller (which builds `UaiSharePickerModalData`) and this test suite
 * share the one rule, instead of it being duplicated or only checkable by mounting the modal.
 */
export function uaiShareHasAttachments(contextIds: string[], resources: ContextResourceModel[]): boolean {
    return contextIds.length > 0 || resources.length > 0;
}

/** The "Share" submit button is enabled only once a recipient has been picked (AC10). */
export function uaiCanSubmitShare(recipientUserKey: string | undefined): boolean {
    return !!recipientUserKey;
}

/**
 * Builds the modal's resolved value. A pure function (rather than inlined in the submit handler) so the
 * shape sent for each mode — and the fact that submitting twice with the same recipient produces the
 * same value rather than being blocked or deduplicated client-side (AC4 — re-sharing is the backend's
 * upsert to handle, not this modal's) — is independently testable without mounting the modal.
 */
export function uaiBuildShareValue(
    recipientUserKey: string,
    scopeMode: UaiConversationShareScopeMode,
): UaiSharePickerModalValue {
    return { recipientUserKey, scopeMode };
}

/**
 * The lang key for the share picker's memory warning, or undefined when there is no memory to warn about.
 * Anyone who reads the chat sees replies shaped by its memory (and its project's). A Collaborator can also
 * change the chat's own memory; a share on one chat never reaches its project's. A project share gives the
 * memory list itself: read by everyone added, changed by a Collaborator.
 */
export function uaiShareMemoryWarningKey(hasMemory: boolean, canChange = false, isProject = false): string | undefined {
    if (!hasMemory) return undefined;
    if (isProject) {
        return canChange
            ? "uaiCopilotWorkspace_shareProjectMemoryCollaboratorWarning"
            : "uaiCopilotWorkspace_shareProjectMemoryViewerWarning";
    }
    return canChange ? "uaiCopilotWorkspace_shareMemoryCollaboratorWarning" : "uaiCopilotWorkspace_shareMemoryWarning";
}
