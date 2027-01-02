import { customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UAI_PROJECT_WORKSPACE_CONTEXT } from "../project-workspace.context-token.js";
import { UAI_PROJECT_CHATS_COLLECTION_ALIAS } from "../../collection/constants.js";
import { UAI_EMPTY_GUID } from "../../types.js";
import type { UaiProjectChatsFilterModel } from "../../collection/types.js";

/** The project editor's Chats tab. */
@customElement("uai-copilot-workspace-project-chats-workspace-view")
export class UaiProjectChatsWorkspaceViewElement extends UmbLitElement {
    @state() private _filter?: UaiProjectChatsFilterModel;

    constructor() {
        super();
        this.consumeContext(UAI_PROJECT_WORKSPACE_CONTEXT, (context) => {
            this.observe(
                context?.unique,
                (unique) => {
                    // A project that isn't saved yet has no chats.
                    this._filter = { projectId: unique === UAI_EMPTY_GUID ? undefined : unique };
                },
                "uaiChatsProjectUnique",
            );
        });
    }

    override render() {
        return html`<umb-collection
            alias=${UAI_PROJECT_CHATS_COLLECTION_ALIAS}
            .filter=${this._filter}
        ></umb-collection>`;
    }
}

export default UaiProjectChatsWorkspaceViewElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-project-chats-workspace-view": UaiProjectChatsWorkspaceViewElement;
    }
}
