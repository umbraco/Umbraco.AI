import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

export const UAI_ARCHIVE_CONVERSATION_MODAL_ALIAS = "Uai.CopilotWorkspace.Modal.ArchiveConversation";

export interface UaiArchiveConversationModalValue {
    /** False archives it for the user alone. */
    forEveryone: boolean;
}

export const UAI_ARCHIVE_CONVERSATION_MODAL = new UmbModalToken<object, UaiArchiveConversationModalValue>(
    UAI_ARCHIVE_CONVERSATION_MODAL_ALIAS,
    { modal: { type: "dialog" } },
);
