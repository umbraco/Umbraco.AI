import { UmbEntityActionBase } from "@umbraco-cms/backoffice/entity-action";
import { uaiResolveProjectLeave, uaiStartLeave } from "../../share/leave/leave.flows.js";
import { UAI_OWNER_LEAVE_CONTEXT } from "../../share/leave/owner-leave.context.js";

/** Leaves a project. An owner gets the dialog for handing it over first. */
export class UaiProjectLeaveAction extends UmbEntityActionBase<never> {
    override async execute(): Promise<void> {
        const id = this.args.unique;
        if (!id) return;
        const ownerLeave = await this.getContext(UAI_OWNER_LEAVE_CONTEXT);
        await uaiStartLeave(this, () => uaiResolveProjectLeave(this, id), ownerLeave);
    }
}

export { UaiProjectLeaveAction as api };
