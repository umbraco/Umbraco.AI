import { UmbDetailRepositoryBase } from "@umbraco-cms/backoffice/repository";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbRequestReloadChildrenOfEntityEvent } from "@umbraco-cms/backoffice/entity-action";
import { UaiEntityActionEvent, dispatchActionEvent } from "@umbraco-ai/core";
import { UaiAgentDetailServerDataSource } from "./agent-detail.server.data-source.js";
import { UAI_AGENT_DETAIL_STORE_CONTEXT } from "./agent-detail.store.js";
import type { UaiAgentDetailModel } from "../../types.js";
import { UAI_AGENT_ENTITY_TYPE, UAI_AGENT_ROOT_ENTITY_TYPE } from "../../constants.js";

/**
 * Repository for Agent detail CRUD operations.
 * Uses UmbDetailRepositoryBase for consistent CMS patterns.
 * Dispatches entity action events after successful CRUD operations.
 */
export class UaiAgentDetailRepository extends UmbDetailRepositoryBase<UaiAgentDetailModel> {
    #dataSource: UaiAgentDetailServerDataSource;

    constructor(host: UmbControllerHost) {
        super(host, UaiAgentDetailServerDataSource, UAI_AGENT_DETAIL_STORE_CONTEXT);
        this.#dataSource = new UaiAgentDetailServerDataSource(host);
    }

    /**
     * Detaches an agent from its template, so the template's values become its own. Can't be undone.
     * Reload the agent afterwards to see its new values.
     */
    async detach(unique: string) {
        const result = await this.#dataSource.detach(unique);
        if (!result.error) {
            dispatchActionEvent(this, UaiEntityActionEvent.updated(unique, UAI_AGENT_ENTITY_TYPE));
        }
        return result;
    }

    override async create(model: UaiAgentDetailModel) {
        const result = await super.create(model, null);
        if (!result.error && result.data) {
            dispatchActionEvent(this, UaiEntityActionEvent.created(result.data.unique, UAI_AGENT_ENTITY_TYPE));
            dispatchActionEvent(
                this,
                new UmbRequestReloadChildrenOfEntityEvent({
                    entityType: UAI_AGENT_ROOT_ENTITY_TYPE,
                    unique: null,
                }),
            );
        }
        return result;
    }

    override async save(model: UaiAgentDetailModel) {
        const result = await super.save(model);
        if (!result.error) {
            dispatchActionEvent(this, UaiEntityActionEvent.updated(model.unique, UAI_AGENT_ENTITY_TYPE));
        }
        return result;
    }

    override async delete(unique: string) {
        const result = await super.delete(unique);
        if (!result.error) {
            dispatchActionEvent(this, UaiEntityActionEvent.deleted(unique, UAI_AGENT_ENTITY_TYPE));
            dispatchActionEvent(
                this,
                new UmbRequestReloadChildrenOfEntityEvent({
                    entityType: UAI_AGENT_ROOT_ENTITY_TYPE,
                    unique: null,
                }),
            );
        }
        return result;
    }
}

export { UaiAgentDetailRepository as api };
