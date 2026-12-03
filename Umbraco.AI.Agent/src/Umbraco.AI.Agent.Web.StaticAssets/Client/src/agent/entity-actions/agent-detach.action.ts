import { UmbEntityActionBase, type UmbEntityActionArgs } from "@umbraco-cms/backoffice/entity-action";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { umbConfirmModal } from "@umbraco-cms/backoffice/modal";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UaiAgentDetailRepository } from "../repository/detail/agent-detail.repository.js";
import { UAI_AGENT_WORKSPACE_CONTEXT } from "../workspace/agent/agent-workspace.context-token.js";

/**
 * Detaches an agent from its template (shown in the workspace ⋯ menu while the agent is linked, even when
 * the template is missing). The template's values become the agent's own and every field becomes
 * editable. It can't be undone, so it confirms first. The editor reloads the agent afterwards, which
 * discards unsaved changes, and the dialog says so. A failed request shows the server's own error.
 */
export class UaiAgentDetachAction extends UmbEntityActionBase<never> {
    constructor(host: UmbControllerHost, args: UmbEntityActionArgs<never>) {
        super(host, args);
    }

    override async execute(): Promise<void> {
        const unique = this.args.unique;
        if (!unique) return;

        await umbConfirmModal(this, {
            headline: "Detach from template",
            content:
                "The template's instructions, tools, knowledge and starter prompts become this agent's own, " +
                "and template updates no longer reach it. This can't be undone. Unsaved changes are discarded.",
            color: "danger",
            confirmLabel: "Detach",
        });

        const { error } = await new UaiAgentDetailRepository(this).detach(unique);
        if (error) return;

        const workspace = await this.getContext(UAI_AGENT_WORKSPACE_CONTEXT);
        await workspace?.load(unique);

        const notifications = await this.getContext(UMB_NOTIFICATION_CONTEXT);
        notifications?.peek("positive", {
            data: { headline: "Detached", message: "The agent no longer uses its template." },
        });
    }
}

export { UaiAgentDetachAction as api };
