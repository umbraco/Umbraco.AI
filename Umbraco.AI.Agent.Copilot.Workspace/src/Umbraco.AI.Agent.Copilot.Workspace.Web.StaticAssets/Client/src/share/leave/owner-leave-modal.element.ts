import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UmbModalRouteRegistrationController } from "@umbraco-cms/backoffice/router";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_USER_PICKER_MODAL } from "@umbraco-cms/backoffice/user";
import { escapeForLocalizedHtml } from "@umbraco-ai/agent";
import { uaiCanPickNewOwner } from "./leave.helpers.js";
import type { UaiOwnerLeaveModalData, UaiOwnerLeaveModalValue } from "./owner-leave-modal.token.js";

/**
 * What an owner sees when they leave: they pick a collaborator to own it first. The user picker is routed,
 * as it closes itself straight away otherwise (Umbraco-CMS#23220), so this dialog must be routed too.
 */
@customElement("uai-copilot-workspace-owner-leave-modal")
export class UaiOwnerLeaveModalElement extends UmbModalBaseElement<UaiOwnerLeaveModalData, UaiOwnerLeaveModalValue> {
    #stay = false;

    @state()
    private _pickerPath?: string;

    constructor() {
        super();
        new UmbModalRouteRegistrationController(this, UMB_USER_PICKER_MODAL)
            .addAdditionalPath("new-owner")
            .onSetup(() => ({
                data: {
                    multiple: false,
                    pickableFilter: (user: { unique: string }) =>
                        uaiCanPickNewOwner(user.unique, this.data?.collaborators ?? []),
                },
                value: { selection: [] },
            }))
            .onSubmit((value) => this.#onPicked(value?.selection[0]))
            .observeRouteBuilder((builder) => (this._pickerPath = builder({})));
    }

    #onPicked(userKey: string | null | undefined) {
        if (!userKey) return;
        this.value = { userKey, stay: this.#stay };
        // The picker is still closing; closing this one in the same turn would lose its path change.
        requestAnimationFrame(() => this._submitModal());
    }

    override render() {
        return html`
            <uui-dialog-layout
                class="uui-text"
                headline=${this.localize.term("uaiCopilotWorkspace_leaveOwnerHeadline")}
            >
                <p>
                    ${this.localize.htmlString(
                        this.localize.term(
                            "uaiCopilotWorkspace_leaveOwnerDescription",
                            escapeForLocalizedHtml(this.data?.name ?? ""),
                        ),
                    )}
                </p>
                <uui-checkbox
                    id="stay"
                    label=${this.localize.term("uaiCopilotWorkspace_leaveStay")}
                    @change=${(e: Event) => (this.#stay = (e.target as HTMLInputElement).checked)}
                ></uui-checkbox>
                <uui-button
                    slot="actions"
                    id="cancel"
                    label=${this.localize.term("general_cancel")}
                    @click=${this._rejectModal}
                ></uui-button>
                <uui-button
                    slot="actions"
                    id="choose-owner"
                    look="primary"
                    label=${this.localize.term("uaiCopilotWorkspace_leaveChooseOwner")}
                    href=${this._pickerPath ?? nothing}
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

export default UaiOwnerLeaveModalElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-owner-leave-modal": UaiOwnerLeaveModalElement;
    }
}
