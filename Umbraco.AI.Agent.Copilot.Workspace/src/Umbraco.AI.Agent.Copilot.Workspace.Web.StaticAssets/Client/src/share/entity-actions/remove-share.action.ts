import { UmbEntityActionBase } from "@umbraco-cms/backoffice/entity-action";
import { UAI_SHARE_ENTITY_CONTEXT } from "../share.entity.js";

/** Takes one person's access away. */
export class UaiRemoveShareAction extends UmbEntityActionBase<never> {
    override async execute(): Promise<void> {
        const context = await this.getContext(UAI_SHARE_ENTITY_CONTEXT);
        const share = context?.getShare();
        if (share) await context?.getTarget()?.remove(share.userKey);
    }
}

export { UaiRemoveShareAction as api };
