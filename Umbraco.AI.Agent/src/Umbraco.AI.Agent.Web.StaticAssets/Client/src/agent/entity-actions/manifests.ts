import { UMB_ENTITY_ACTION_GROUP_CREATE } from "@umbraco-cms/backoffice/entity-action";
import { UAI_AGENT_ENTITY_TYPE, UAI_AGENT_ROOT_ENTITY_TYPE } from "../constants.js";
import { UAI_AGENT_TEMPLATE_LINKED_CONDITION_ALIAS } from "../workspace/agent/agent-template-linked.condition.constants.js";

export const agentEntityActionManifests: Array<UmbExtensionManifest> = [
    {
        type: "entityAction",
        kind: "default",
        group: UMB_ENTITY_ACTION_GROUP_CREATE,
        alias: "UmbracoAIAgent.EntityAction.Agent.Create",
        name: "Create Agent Entity Action",
        weight: 1200,
        api: () => import("./agent-create.action.js"),
        forEntityTypes: [UAI_AGENT_ROOT_ENTITY_TYPE],
        meta: {
            icon: "icon-add",
            label: "Create",
        },
    },
    {
        type: "entityAction",
        kind: "default",
        alias: "UmbracoAIAgent.EntityAction.Agent.Detach",
        name: "Detach Agent From Template Entity Action",
        weight: 200,
        api: () => import("./agent-detach.action.js"),
        forEntityTypes: [UAI_AGENT_ENTITY_TYPE],
        meta: {
            icon: "icon-unlink",
            label: "Detach from template",
        },
        // Only in the agent editor, and only while the agent is linked (installed or missing).
        conditions: [{ alias: UAI_AGENT_TEMPLATE_LINKED_CONDITION_ALIAS }],
    },
    {
        type: "entityAction",
        kind: "delete",
        alias: "UmbracoAIAgent.EntityAction.Agent.Delete",
        name: "Delete Agent Entity Action",
        weight: 100,
        api: () => import("./agent-delete.action.js"),
        forEntityTypes: [UAI_AGENT_ENTITY_TYPE],
        meta: {
            icon: "icon-trash",
            label: "#actions_delete",
        },
    },
];
