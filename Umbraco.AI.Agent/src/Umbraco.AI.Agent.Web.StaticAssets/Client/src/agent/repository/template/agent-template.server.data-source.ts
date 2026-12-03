import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { AgentsService } from "../../../api/index.js";
import { UaiAgentTypeMapper } from "../../type-mapper.js";

/**
 * Server data source for the installed agent templates.
 */
export class UaiAgentTemplateServerDataSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    /**
     * Gets every installed agent template, with any problems found in each.
     */
    async getAll() {
        const { data, error } = await tryExecute(this.#host, AgentsService.getAgentTemplates());

        if (error || !data) {
            return { error };
        }

        return { data: data.map((template) => UaiAgentTypeMapper.toTemplateItem(template)) };
    }
}
