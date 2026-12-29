import { css, customElement, html } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import type { UaiArchiveConversationModalValue } from "./archive-conversation-modal.token.js";

/** Asks a shared chat's owner who they are archiving it for. "Just me" is preselected. */
@customElement("uai-copilot-workspace-archive-conversation-modal")
export class UaiArchiveConversationModalElement extends UmbModalBaseElement<object, UaiArchiveConversationModalValue> {
    #forEveryone = false;

    #onChange(event: Event) {
        this.#forEveryone = (event.target as HTMLInputElement).value === "everyone";
    }

    #onSubmit() {
        this.value = { forEveryone: this.#forEveryone };
        this._submitModal();
    }

    override render() {
        const question = this.localize.term("uaiCopilotWorkspace_archiveQuestion");
        return html`
            <uui-dialog-layout class="uui-text" headline=${this.localize.term("uaiCopilotWorkspace_archiveHeadline")}>
                <p>${question}</p>
                <uui-radio-group name="archive-for" label=${question} value="me" @change=${this.#onChange}>
                    <uui-radio value="me" label=${this.localize.term("uaiCopilotWorkspace_archiveForMe")}></uui-radio>
                    <uui-radio
                        value="everyone"
                        label=${this.localize.term("uaiCopilotWorkspace_archiveForEveryone")}
                    ></uui-radio>
                </uui-radio-group>
                <uui-button
                    slot="actions"
                    id="cancel"
                    label=${this.localize.term("general_cancel")}
                    @click=${this._rejectModal}
                ></uui-button>
                <uui-button
                    slot="actions"
                    id="archive"
                    look="primary"
                    label=${this.localize.term("uaiCopilotWorkspace_actionArchive")}
                    @click=${this.#onSubmit}
                ></uui-button>
            </uui-dialog-layout>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            uui-dialog-layout {
                max-inline-size: 60ch;
            }
        `,
    ];
}

export default UaiArchiveConversationModalElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-archive-conversation-modal": UaiArchiveConversationModalElement;
    }
}
