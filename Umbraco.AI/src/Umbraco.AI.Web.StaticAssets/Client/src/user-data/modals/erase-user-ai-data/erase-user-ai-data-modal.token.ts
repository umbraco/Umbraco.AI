import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

/** Data passed to the erase dialog. */
export interface UaiEraseUserAiDataModalData {
    userKey: string;
    userName: string;
}

/** Danger confirm dialog that runs the erase itself, so a failed call keeps it open. */
export const UAI_ERASE_USER_AI_DATA_MODAL = new UmbModalToken<UaiEraseUserAiDataModalData, undefined>(
    "Uai.Modal.EraseUserAiData",
    { modal: { type: "dialog" } },
);
