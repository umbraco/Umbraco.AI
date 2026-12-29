import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { UaiHandOverTarget } from "./leave.flows.js";

export const UAI_OWNER_LEAVE_MODAL_ALIAS = "Uai.CopilotWorkspace.Modal.OwnerLeave";

export type UaiOwnerLeaveModalData = Omit<UaiHandOverTarget, "mode">;

export interface UaiOwnerLeaveModalValue {
    userKey: string;
    /** True to stay on as a collaborator. */
    stay: boolean;
}

export const UAI_OWNER_LEAVE_MODAL = new UmbModalToken<UaiOwnerLeaveModalData, UaiOwnerLeaveModalValue>(
    UAI_OWNER_LEAVE_MODAL_ALIAS,
    { modal: { type: "dialog" } },
);
