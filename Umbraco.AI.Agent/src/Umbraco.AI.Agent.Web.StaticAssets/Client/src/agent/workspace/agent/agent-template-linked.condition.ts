import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type {
    UmbConditionConfigBase,
    UmbConditionControllerArguments,
    UmbExtensionCondition,
} from "@umbraco-cms/backoffice/extension-api";
import { UmbConditionBase } from "@umbraco-cms/backoffice/extension-registry";
import { UAI_AGENT_WORKSPACE_CONTEXT } from "./agent-workspace.context-token.js";

export { UAI_AGENT_TEMPLATE_LINKED_CONDITION_ALIAS } from "./agent-template-linked.condition.constants.js";

/**
 * Workspace condition that permits an extension only while the open agent is linked to a template,
 * whether the template is installed or missing. Outside the agent workspace it's never permitted.
 */
export class UaiAgentTemplateLinkedCondition
    extends UmbConditionBase<UmbConditionConfigBase>
    implements UmbExtensionCondition
{
    constructor(host: UmbControllerHost, args: UmbConditionControllerArguments<UmbConditionConfigBase>) {
        super(host, args);

        this.consumeContext(UAI_AGENT_WORKSPACE_CONTEXT, (context) => {
            if (!context) {
                this.permitted = false;
                return;
            }

            this.observe(
                context.model,
                (model) => {
                    this.permitted = !!model?.templateId && model.templateStatus !== "none";
                },
                "templateLinkedObserver",
            );
        });
    }
}

export { UaiAgentTemplateLinkedCondition as api };
