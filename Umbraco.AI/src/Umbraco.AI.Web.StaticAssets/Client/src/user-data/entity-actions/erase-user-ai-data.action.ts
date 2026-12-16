import type { UmbEntityActionArgs } from "@umbraco-cms/backoffice/entity-action";
import { UmbEntityActionBase } from "@umbraco-cms/backoffice/entity-action";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UmbUserItemRepository } from "@umbraco-cms/backoffice/user";
import { UAI_ERASE_USER_AI_DATA_MODAL } from "../modals/erase-user-ai-data/erase-user-ai-data-modal.token.js";

export class UaiEraseUserAiDataEntityAction extends UmbEntityActionBase<never> {
    constructor(host: UmbControllerHost, args: UmbEntityActionArgs<never>) {
        super(host, args);
    }

    override async execute() {
        const userKey = this.args.unique;
        if (!userKey) throw new Error("Unique is not available");

        const { data } = await new UmbUserItemRepository(this).requestItems([userKey]);
        if (!data?.length) throw new Error("Item not found.");

        // Cancelling or closing the dialog rejects; that is not an error.
        await umbOpenModal(this, UAI_ERASE_USER_AI_DATA_MODAL, {
            data: { userKey, userName: data[0].name },
        }).catch(() => undefined);
    }
}

export { UaiEraseUserAiDataEntityAction as api };
