import type { UmbConditionConfigBase, UmbConditionControllerArguments } from "@umbraco-cms/backoffice/extension-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbConditionBase } from "@umbraco-cms/backoffice/extension-registry";
import { UAI_KNOWLEDGE_SETS_INSTALLED_CONDITION_ALIAS } from "../constants.js";
import { uaiHasInstalledKnowledgeSets } from "../knowledge-sets-installed.js";

export type UaiKnowledgeSetsInstalledConditionConfig = UmbConditionConfigBase<
    typeof UAI_KNOWLEDGE_SETS_INSTALLED_CONDITION_ALIAS
>;

/**
 * Permitted when at least one knowledge set is installed. Hides the Knowledge Sets menu item and
 * editors on sites where no package ships a set, which is most of them.
 */
export class UaiKnowledgeSetsInstalledCondition extends UmbConditionBase<UaiKnowledgeSetsInstalledConditionConfig> {
    constructor(
        host: UmbControllerHost,
        args: UmbConditionControllerArguments<UaiKnowledgeSetsInstalledConditionConfig>,
    ) {
        super(host, args);
        uaiHasInstalledKnowledgeSets().then((installed) => {
            this.permitted = installed;
        });
    }
}

export { UaiKnowledgeSetsInstalledCondition as api };
