import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { UaiAgentTemplateItem, UaiAgentType } from "../../types.js";

export interface UaiAgentCreateOptionsModalData {
    headline?: string;
    /** Whether to offer the agent types. Off when only templates are offered. Defaults to true. */
    showAgentTypes?: boolean;
    /** Whether workflows are installed, so orchestrated agents can be created. */
    hasWorkflows?: boolean;
    /** The installed templates to offer. */
    templates?: UaiAgentTemplateItem[];
}

/**
 * The choice made: an agent type to create a blank agent of, or a template to create a linked agent from.
 */
export type UaiAgentCreateOptionsModalValue = { agentType: UaiAgentType } | { templateId: string };

export const UAI_AGENT_CREATE_OPTIONS_MODAL = new UmbModalToken<
    UaiAgentCreateOptionsModalData,
    UaiAgentCreateOptionsModalValue
>("UmbracoAIAgent.Modal.Agent.CreateOptions", {
    modal: {
        type: "dialog",
        size: "small",
    },
});
