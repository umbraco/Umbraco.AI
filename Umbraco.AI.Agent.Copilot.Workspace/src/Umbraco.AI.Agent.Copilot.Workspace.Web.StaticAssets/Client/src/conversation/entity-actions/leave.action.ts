import { UmbEntityActionBase, type UmbEntityActionArgs } from "@umbraco-cms/backoffice/entity-action";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import {
    UAI_CONVERSATION_ENTITY_CONTEXT,
    type UaiConversationEntityContext,
} from "../entity/conversation-entity.context.js";
import { uaiViewerModel } from "../../share/leave/leave.helpers.js";
import { uaiResolveConversationLeave, uaiStartLeave } from "../../share/leave/leave.flows.js";
import { UAI_OWNER_LEAVE_CONTEXT } from "../../share/leave/owner-leave.context.js";

/** Leaves a chat. An owner gets the dialog for handing it over first. */
export class UaiConversationLeaveAction extends UmbEntityActionBase<never> {
    #context?: UaiConversationEntityContext;

    constructor(host: UmbControllerHost, args: UmbEntityActionArgs<never>) {
        super(host, args);
        this.consumeContext(UAI_CONVERSATION_ENTITY_CONTEXT, (context) => (this.#context = context));
    }

    override async execute(): Promise<void> {
        const id = this.args.unique;
        if (!id) return;
        const ownerLeave = await this.getContext(UAI_OWNER_LEAVE_CONTEXT);
        // Read from the server: the row's own copy may be older than who has access now.
        await uaiStartLeave(
            this,
            () =>
                uaiResolveConversationLeave(this, id, {
                    sharedRow: this.#context?.getSharedRow(),
                    model: uaiViewerModel(this.#context?.getModel()),
                }),
            ownerLeave,
        );
    }
}

export { UaiConversationLeaveAction as api };
