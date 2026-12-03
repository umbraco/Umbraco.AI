import { UMB_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/workspace";
import { UmbPathPattern } from "@umbraco-cms/backoffice/router";
import { UAI_AI_SECTION_PATHNAME } from "@umbraco-ai/core";
import { UAI_AGENT_ENTITY_TYPE } from "../../constants.js";

export const UAI_AGENT_WORKSPACE_PATH = UMB_WORKSPACE_PATH_PATTERN.generateAbsolute({
    sectionName: UAI_AI_SECTION_PATHNAME,
    entityType: UAI_AGENT_ENTITY_TYPE,
});

export const UAI_CREATE_AGENT_WORKSPACE_PATH_PATTERN = new UmbPathPattern<{ agentType: string }>(
    "create/:agentType",
    UAI_AGENT_WORKSPACE_PATH,
);

export const UAI_CREATE_AGENT_FROM_TEMPLATE_WORKSPACE_PATH_PATTERN = new UmbPathPattern<{ templateId: string }>(
    "create/template/:templateId",
    UAI_AGENT_WORKSPACE_PATH,
);

export const UAI_EDIT_AGENT_WORKSPACE_PATH_PATTERN = new UmbPathPattern<{ unique: string }>(
    "edit/:unique",
    UAI_AGENT_WORKSPACE_PATH,
);
