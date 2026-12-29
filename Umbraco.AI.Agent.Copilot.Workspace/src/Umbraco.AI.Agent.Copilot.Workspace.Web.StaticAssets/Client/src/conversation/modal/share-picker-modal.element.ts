import { css, customElement, html, nothing, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UmbUserPickerInputContext, type UmbUserItemModel } from "@umbraco-cms/backoffice/user";
import { uaiSameKey } from "../../hub/hub.types.js";
import {
    UAI_DEFAULT_SHARE_SCOPE_MODE,
    uaiBuildShareValue,
    uaiCanPickShareRecipient,
    uaiCanSubmitShare,
    uaiShareChoice,
    uaiShareMemoryWarningKey,
    uaiShareScopeMode,
} from "./share-picker-modal.helpers.js";
import type {
    UaiShareRole,
    UaiSharePickerModalData,
    UaiSharePickerModalValue,
    UaiShareUpdates,
} from "./share-picker-modal.token.js";

/**
 * Single-recipient share form: a one-item user-picker field (built on `UmbUserPickerInputContext`,
 * the same picker context a user-picker property editor uses — `max = 1` makes it open
 * `UMB_USER_PICKER_MODAL` with `multiple: false`), a Role select with an Updates select for a Viewer.
 * The picker opens through the context's `modalRoute` link, not `openPicker()`: since CMS 17.2 the
 * user picker modal closes itself straight away when opened without a route (Umbraco-CMS#23220).
 * A disclosure banner shows only when the conversation has attachments. Resolves
 * `{ recipientUserKey, scopeMode }` on submit — it does not call `UaiConversationRepository.share()`
 * itself; its caller (the "Shared with" section's "Choose" button, SC-14) does that after the modal
 * resolves, same split as `UAI_RENAME_CONVERSATION_MODAL`.
 */
@customElement("uai-copilot-workspace-share-picker-modal")
export class UaiSharePickerModalElement extends UmbModalBaseElement<UaiSharePickerModalData, UaiSharePickerModalValue> {
    #picker = new UmbUserPickerInputContext(this);
    /** Whether Role and Updates show someone's current share rather than the default or the user's choice. */
    #choiceFromShare = false;

    @state()
    private _recipient?: UmbUserItemModel;

    @state()
    private _role: UaiShareRole = "Viewer";

    @state()
    private _updates: UaiShareUpdates = UAI_DEFAULT_SHARE_SCOPE_MODE;

    @state()
    private _pickerRoute?: string;

    constructor() {
        super();
        this.#picker.max = 1;
        this.observe(this.#picker.selectedItems, (items) => (this._recipient = items[0]), "_observeRecipient");
        this.observe(this.#picker.modalRoute, (route) => (this._pickerRoute = route), "_observePickerRoute");
    }

    override willUpdate(changed: PropertyValues) {
        super.willUpdate(changed);
        // Private state is in the map under its name, which the typed keys leave out.
        const state = changed as Map<PropertyKey, unknown>;
        const previous = state.get("_recipient") as UmbUserItemModel | undefined;
        if (state.has("_recipient") && previous?.unique !== this._recipient?.unique) this.#startFromCurrentAccess();
        if (!changed.has("data")) return;
        const excluded = this.data?.excludedUserKeys ?? [];
        this.#picker.setModalData({
            pickableFilter: (user: { unique: string }) => uaiCanPickShareRecipient(user.unique, excluded),
        });
    }

    // Otherwise sharing again with someone would quietly lower them to the default. A choice the user made
    // themselves stays for someone new; one taken from the last person's share doesn't carry over.
    #startFromCurrentAccess() {
        const share = this.data?.currentShares?.find((s) => uaiSameKey(s.userKey, this._recipient?.unique));
        if (!share && !this.#choiceFromShare) return;
        this.#choiceFromShare = !!share;
        const { role, updates } = uaiShareChoice(share?.scopeMode);
        this._role = role;
        this._updates = updates;
    }

    get #isProject(): boolean {
        return this.data?.kind === "project";
    }

    get #offersUpdates(): boolean {
        return this.data?.viewerUpdates ?? true;
    }

    #onRoleChange(event: UmbChangeEvent) {
        event.stopPropagation();
        this.#choiceFromShare = false;
        this._role = (event.target as HTMLElement & { value: string }).value as UaiShareRole;
    }

    #onUpdatesChange(event: UmbChangeEvent) {
        event.stopPropagation();
        this.#choiceFromShare = false;
        this._updates = (event.target as HTMLElement & { value: string }).value as UaiShareUpdates;
    }

    #onSubmit() {
        if (!this._recipient) return;
        this.value = uaiBuildShareValue(
            this._recipient.unique,
            uaiShareScopeMode(this._role, this._updates, this.#offersUpdates),
        );
        this._submitModal();
    }

    #renderSelect(
        id: string,
        labelKey: string,
        descriptionKey: string,
        value: string,
        options: Array<[value: string, nameKey: string]>,
        onChange: (event: UmbChangeEvent) => void,
    ) {
        const label = this.localize.term(labelKey);
        return html`
            <umb-property-layout
                orientation="vertical"
                label=${label}
                description=${this.localize.term(descriptionKey)}
            >
                <div slot="editor">
                    <uui-select
                        id=${id}
                        label=${label}
                        .value=${value}
                        .options=${options.map(([option, nameKey]) => ({
                            name: this.localize.term(nameKey),
                            value: option,
                            selected: option === value,
                        }))}
                        @change=${onChange}
                    ></uui-select>
                </div>
            </umb-property-layout>
        `;
    }

    #renderRole() {
        return this.#renderSelect(
            "role",
            "uaiCopilotWorkspace_shareRoleLabel",
            this.#isProject && this._role === "Viewer"
                ? "uaiCopilotWorkspace_shareRoleViewerHelpProject"
                : `uaiCopilotWorkspace_shareRole${this._role}Help`,
            this._role,
            [
                ["Collaborator", "uaiCopilotWorkspace_shareRoleCollaboratorOption"],
                ["Viewer", "uaiCopilotWorkspace_shareRoleViewerOption"],
            ],
            (event) => this.#onRoleChange(event),
        );
    }

    #renderUpdates() {
        if (this._role !== "Viewer" || !this.#offersUpdates) return nothing;
        return this.#renderSelect(
            "updates",
            "uaiCopilotWorkspace_shareUpdatesLabel",
            `uaiCopilotWorkspace_shareUpdates${this._updates}Help`,
            this._updates,
            [
                ["Live", "uaiCopilotWorkspace_shareUpdatesLive"],
                ["Snapshot", "uaiCopilotWorkspace_shareUpdatesSnapshot"],
            ],
            (event) => this.#onUpdatesChange(event),
        );
    }

    #renderMemoryWarning() {
        const key = uaiShareMemoryWarningKey(
            this.data?.hasMemory ?? false,
            this._role === "Collaborator" &&
                ((this.#isProject ? this.data?.hasMemory : this.data?.hasChatMemory) ?? false),
            this.#isProject,
        );
        if (!key) return nothing;
        return html`
            <div class="disclosure-banner" id="memory-warning">
                <uui-icon name="icon-alert"></uui-icon>
                <span>${this.localize.term(key)}</span>
            </div>
        `;
    }

    override render() {
        const headline = this.localize.term("uaiCopilotWorkspace_sharePickerHeadline", this.data?.title ?? "");
        return html`
            <umb-body-layout headline=${headline}>
                <uui-box>
                    <umb-property-layout
                        orientation="vertical"
                        label=${this.localize.term("uaiCopilotWorkspace_sharePersonLabel")}
                        description=${this.localize.term("uaiCopilotWorkspace_sharePersonHelp")}
                    >
                        <div slot="editor">
                            ${this._recipient
                                ? html`
                                      <uui-ref-node-user
                                          name=${this._recipient.name}
                                          detail=${this.localize.term("uaiCopilotWorkspace_sharePickDifferentPerson")}
                                          href=${this._pickerRoute ?? nothing}
                                      ></uui-ref-node-user>
                                  `
                                : html`
                                      <uui-button
                                          id="choose-person"
                                          look="placeholder"
                                          label=${this.localize.term("uaiCopilotWorkspace_sharePersonChoose")}
                                          href=${this._pickerRoute ?? nothing}
                                      ></uui-button>
                                  `}
                        </div>
                    </umb-property-layout>

                    ${this.#renderRole()} ${this.#renderUpdates()}
                    ${this.#isProject
                        ? html`
                              <div class="disclosure-banner" id="project-notice">
                                  <uui-icon name="icon-alert"></uui-icon>
                                  <span>${this.localize.term("uaiCopilotWorkspace_shareProjectNotice")}</span>
                              </div>
                          `
                        : nothing}
                    ${this.data?.hasAttachments
                        ? html`
                              <div class="disclosure-banner">
                                  <uui-icon name="icon-alert"></uui-icon>
                                  <span
                                      >${this.localize.term(
                                          this.#isProject
                                              ? "uaiCopilotWorkspace_shareDisclosureBannerProject"
                                              : "uaiCopilotWorkspace_shareDisclosureBanner",
                                      )}</span
                                  >
                              </div>
                          `
                        : nothing}
                    ${this.#renderMemoryWarning()}
                </uui-box>

                <uui-button
                    slot="actions"
                    id="cancel"
                    label=${this.localize.term("general_cancel")}
                    @click=${this._rejectModal}
                ></uui-button>
                <uui-button
                    slot="actions"
                    id="submit"
                    color="positive"
                    look="primary"
                    label=${this.localize.term("uaiCopilotWorkspace_shareSubmit")}
                    ?disabled=${!uaiCanSubmitShare(this._recipient?.unique)}
                    @click=${this.#onSubmit}
                ></uui-button>
            </umb-body-layout>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            /* flex, not block: as a link (href) its inner <a> would otherwise overflow the field. */
            #choose-person {
                display: flex;
            }

            uui-select {
                width: 100%;
            }

            .disclosure-banner {
                display: flex;
                align-items: flex-start;
                gap: var(--uui-size-space-3);
                margin-top: var(--uui-size-space-4);
                padding: var(--uui-size-space-4);
                background: var(--uui-color-warning);
                color: var(--uui-color-warning-contrast);
                border-radius: var(--uui-border-radius);
            }

            .disclosure-banner uui-icon {
                flex-shrink: 0;
            }
        `,
    ];
}

export default UaiSharePickerModalElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-share-picker-modal": UaiSharePickerModalElement;
    }
}
