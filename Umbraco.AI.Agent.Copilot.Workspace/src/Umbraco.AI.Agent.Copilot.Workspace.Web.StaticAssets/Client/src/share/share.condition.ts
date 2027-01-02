import { UmbConditionBase } from "@umbraco-cms/backoffice/extension-registry";
import type {
    UmbConditionConfigBase,
    UmbConditionControllerArguments,
    UmbExtensionCondition,
} from "@umbraco-cms/backoffice/extension-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UAI_SHARE_ENTITY_CONTEXT } from "./share.entity.js";

export const UAI_SHARE_CONDITION = "Uai.CopilotWorkspace.Condition.Share";

/** `owner`: the user manages the shares. `handOver`: they may pass ownership on. `collaborative`: the row's role. */
export type UaiShareMatch = "owner" | "handOver" | "collaborative";

export interface UaiShareConditionConfig extends UmbConditionConfigBase {
    match: UaiShareMatch;
}

/** Permits a share row's entity action. Not permitted until the row says otherwise. */
export class UaiShareCondition extends UmbConditionBase<UaiShareConditionConfig> implements UmbExtensionCondition {
    constructor(host: UmbControllerHost, args: UmbConditionControllerArguments<UaiShareConditionConfig>) {
        super(host, args);
        this.consumeContext(UAI_SHARE_ENTITY_CONTEXT, (context) => {
            if (!context) return;
            const flags = {
                owner: context.isOwner,
                handOver: context.canHandOver,
                collaborative: context.isCollaborative,
            };
            this.observe(flags[this.config.match], (value) => (this.permitted = value === true), "uaiShareFlag");
        });
    }
}

export { UaiShareCondition as api };
