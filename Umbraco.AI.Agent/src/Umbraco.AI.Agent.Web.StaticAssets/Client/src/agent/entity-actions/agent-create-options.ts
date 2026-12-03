import type { UmbClassInterface } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { AgentsService } from "../../api/sdk.gen.js";
import { UaiAgentTypeMapper } from "../type-mapper.js";
import type { UaiAgentTemplateItem, UaiAgentType } from "../types.js";
import {
    UAI_CREATE_AGENT_FROM_TEMPLATE_WORKSPACE_PATH_PATTERN,
    UAI_CREATE_AGENT_WORKSPACE_PATH_PATTERN,
} from "../workspace/agent/paths.js";
import type { UaiAgentCreateOptionsModalData } from "../modals/create-options/agent-create-options-modal.token.js";
import { UAI_AGENT_CREATE_OPTIONS_MODAL } from "../modals/create-options/agent-create-options-modal.token.js";

/**
 * What can be created besides a standard agent: orchestrated agents (when workflows are installed) and
 * agents from the installed templates.
 */
export interface UaiAgentCreateOptions {
    hasWorkflows: boolean;
    templates: UaiAgentTemplateItem[];
}

/**
 * Reads the installed workflows and templates.
 * @param host - The controller host.
 * @returns The create options.
 */
export async function getAgentCreateOptions(host: UmbControllerHost): Promise<UaiAgentCreateOptions> {
    const [workflows, templates] = await Promise.all([
        tryExecute(host, AgentsService.getAgentWorkflows()),
        tryExecute(host, AgentsService.getAgentTemplates()),
    ]);

    return {
        hasWorkflows: Array.isArray(workflows.data) && workflows.data.length > 0,
        templates: (templates.data ?? []).map((t) => UaiAgentTypeMapper.toTemplateItem(t)),
    };
}

/**
 * Opens the create-options modal and goes to the create workspace for the choice made.
 * @param host - The controller host.
 * @param data - What the modal offers.
 */
export async function openAgentCreateOptions(host: UmbClassInterface, data: UaiAgentCreateOptionsModalData) {
    const modalManager = await host.getContext(UMB_MODAL_MANAGER_CONTEXT);
    if (!modalManager) return;

    const result = await modalManager
        .open(host, UAI_AGENT_CREATE_OPTIONS_MODAL, { data })
        .onSubmit()
        .catch(() => undefined);

    if (!result) return;

    if ("templateId" in result) {
        navigateToCreateAgentFromTemplate(result.templateId);
    } else {
        navigateToCreateAgent(result.agentType);
    }
}

/**
 * Goes to the create workspace for a blank agent of a type.
 * @param agentType - The agent type.
 */
export function navigateToCreateAgent(agentType: UaiAgentType) {
    history.pushState(null, "", UAI_CREATE_AGENT_WORKSPACE_PATH_PATTERN.generateAbsolute({ agentType }));
}

/**
 * Goes to the create workspace for an agent linked to a template.
 * @param templateId - The template ID.
 */
export function navigateToCreateAgentFromTemplate(templateId: string) {
    history.pushState(
        null,
        "",
        UAI_CREATE_AGENT_FROM_TEMPLATE_WORKSPACE_PATH_PATTERN.generateAbsolute({
            templateId: encodeURIComponent(templateId),
        }),
    );
}
