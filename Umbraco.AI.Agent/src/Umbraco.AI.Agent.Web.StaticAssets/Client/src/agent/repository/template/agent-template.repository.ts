import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbRepositoryBase } from "@umbraco-cms/backoffice/repository";
import { UaiAgentTemplateServerDataSource } from "./agent-template.server.data-source.js";

/**
 * Repository for the installed agent templates that agents can be created from.
 */
export class UaiAgentTemplateRepository extends UmbRepositoryBase {
    #source: UaiAgentTemplateServerDataSource;

    constructor(host: UmbControllerHost) {
        super(host);
        this.#source = new UaiAgentTemplateServerDataSource(host);
    }

    /**
     * Requests every installed agent template.
     */
    async requestTemplates() {
        return this.#source.getAll();
    }

    /**
     * Requests one installed agent template.
     * @param templateId - The template ID.
     * @returns The template, or undefined when it isn't installed.
     */
    async requestTemplate(templateId: string) {
        const { data, error } = await this.#source.getAll();
        return { data: data?.find((template) => template.id === templateId), error };
    }
}
