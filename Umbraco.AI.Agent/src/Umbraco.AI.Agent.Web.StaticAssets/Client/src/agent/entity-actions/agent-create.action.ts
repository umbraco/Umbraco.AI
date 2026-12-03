import type { UmbEntityActionArgs } from "@umbraco-cms/backoffice/entity-action";
import { UmbEntityActionBase } from "@umbraco-cms/backoffice/entity-action";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { getAgentCreateOptions, navigateToCreateAgent, openAgentCreateOptions } from "./agent-create-options.js";

/**
 * Entity action for creating a new agent.
 * If workflows or templates are available, opens the create-options modal.
 * Otherwise, navigates directly to create a standard agent.
 */
export class UaiAgentCreateEntityAction extends UmbEntityActionBase<never> {
    constructor(host: UmbControllerHost, args: UmbEntityActionArgs<never>) {
        super(host, args);
    }

    override async execute() {
        const { hasWorkflows, templates } = await getAgentCreateOptions(this);

        if (!hasWorkflows && templates.length === 0) {
            navigateToCreateAgent("standard");
            return;
        }

        await openAgentCreateOptions(this, { headline: "Create Agent", hasWorkflows, templates });
    }
}

export { UaiAgentCreateEntityAction as api };
