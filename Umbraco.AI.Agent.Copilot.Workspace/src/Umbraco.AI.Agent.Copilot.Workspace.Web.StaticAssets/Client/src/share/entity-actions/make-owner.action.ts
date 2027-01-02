import { UmbEntityActionBase } from "@umbraco-cms/backoffice/entity-action";
import { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";
import { umbConfirmModal } from "@umbraco-cms/backoffice/modal";
import { escapeForLocalizedHtml } from "@umbraco-ai/agent";
import { UAI_SHARE_ENTITY_CONTEXT } from "../share.entity.js";

/** Hands the shared thing to one of its collaborators, after asking. */
export class UaiMakeOwnerShareAction extends UmbEntityActionBase<never> {
    override async execute(): Promise<void> {
        const context = await this.getContext(UAI_SHARE_ENTITY_CONTEXT);
        const share = context?.getShare();
        const target = context?.getTarget();
        if (!share || !target) return;

        const localize = new UmbLocalizationController(this);
        try {
            await umbConfirmModal(this, {
                headline: localize.term("uaiCopilotWorkspace_shareMakeOwner"),
                // The dialog renders its content as HTML.
                content: localize.term(
                    "uaiCopilotWorkspace_shareMakeOwnerConfirm",
                    escapeForLocalizedHtml(share.userName),
                ),
                confirmLabel: localize.term("uaiCopilotWorkspace_shareMakeOwner"),
            });
        } catch {
            return; // Cancelled: nothing changes.
        }
        await target.makeOwner(share.userKey);
    }
}

export { UaiMakeOwnerShareAction as api };
