import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import type { PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbEntityContext } from "@umbraco-cms/backoffice/entity";
import { UaiConversationEntityContext } from "../../../conversation/entity/conversation-entity.context.js";
import { uaiHasConversationActions } from "../../../share/leave/leave.helpers.js";
import type { UaiProjectChatItemModel } from "../types.js";

/** A row's ⋯ menu: the chat's own entity actions, as in the sidebar. */
@customElement("uai-copilot-workspace-project-chat-actions")
export class UaiProjectChatActionsElement extends UmbLitElement {
    #entityContext = new UmbEntityContext(this);
    #conversationContext = new UaiConversationEntityContext(this);

    @property({ attribute: false })
    item?: UaiProjectChatItemModel;

    override willUpdate(changed: PropertyValues) {
        super.willUpdate(changed);
        if (changed.has("item") && this.item) {
            this.#entityContext.setEntityType(this.item.entityType);
            this.#entityContext.setUnique(this.item.unique);
            this.#conversationContext.setModel(this.item);
        }
    }

    override render() {
        const item = this.item;
        if (!item || !uaiHasConversationActions(item)) return nothing;
        const title = item.title?.trim() || this.localize.term("uaiCopilotWorkspace_untitledConversation");
        return html`<umb-entity-actions-dropdown compact .label=${title}>
            <uui-symbol-more slot="label"></uui-symbol-more>
        </umb-entity-actions-dropdown>`;
    }
}

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-project-chat-actions": UaiProjectChatActionsElement;
    }
}
