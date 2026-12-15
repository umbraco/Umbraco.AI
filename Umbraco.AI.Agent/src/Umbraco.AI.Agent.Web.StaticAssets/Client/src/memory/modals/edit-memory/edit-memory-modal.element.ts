import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UaiMemoryRepository } from "../../repository/memory.repository.js";
import { formatMemoryDate, fromDateInputValue, getProblemMessage, toDateInputValue } from "../../format.js";
import { UAI_MEMORY_MAX_LENGTH } from "../../types.js";
import type { UaiEditMemoryModalData, UaiEditMemoryModalValue } from "./edit-memory-modal.token.js";

@customElement("uai-edit-memory-modal")
export class UaiEditMemoryModalElement extends UmbModalBaseElement<UaiEditMemoryModalData, UaiEditMemoryModalValue> {
    #repository = new UaiMemoryRepository(this);

    @state() private _text = "";
    @state() private _expiresOn = "";
    @state() private _error?: string;
    @state() private _saving = false;

    override connectedCallback() {
        super.connectedCallback();
        this._text = this.data?.memory.text ?? "";
        this._expiresOn = toDateInputValue(this.data?.memory.expiresAt);
    }

    get #overLimit() {
        return this._text.length > UAI_MEMORY_MAX_LENGTH;
    }

    get #canSave() {
        return !this._saving && this._text.trim().length > 0 && !this.#overLimit;
    }

    async #save() {
        const memory = this.data?.memory;
        if (!memory || !this.#canSave) return;
        this._saving = true;
        this._error = undefined;
        const { data, error } = await this.#repository.update(memory.id, {
            text: this._text.trim(),
            expiresAt: fromDateInputValue(this._expiresOn),
        });
        this._saving = false;
        if (error || !data) {
            // The server's reason (e.g. "looks like a password or key") shows under the field; the dialog stays open.
            this._error = getProblemMessage(error) ?? this.localize.term("uaiMemory_saveFailed");
            return;
        }
        this.value = { memory: data };
        this.modalContext?.submit();
    }

    #renderSavedBy() {
        const memory = this.data?.memory;
        if (!memory) return nothing;
        const name = memory.savedBy?.name ?? this.localize.term("uaiMemory_deletedUser");
        const date = formatMemoryDate(memory.dateCreated);
        const location = this.data?.location;
        return html`<p class="saved-by">
            ${location
                ? this.localize.term("uaiMemory_savedByIn", name, date, location)
                : this.localize.term("uaiMemory_savedBy", name, date)}
        </p>`;
    }

    override render() {
        const length = this._text.length;
        return html`
            <uui-dialog-layout headline=${this.localize.term("uaiMemory_editHeadline")}>
                ${this.#renderSavedBy()}
                <umb-property-layout
                    orientation="vertical"
                    label=${this.localize.term("uaiMemory_memory")}
                    description=${this.localize.term("uaiMemory_textDescription")}
                    ?invalid=${!!this._error || this.#overLimit}
                >
                    <div slot="editor" class="editor">
                        <uui-textarea
                            label=${this.localize.term("uaiMemory_memory")}
                            .value=${this._text}
                            rows="4"
                            class=${this._error || this.#overLimit ? "invalid" : ""}
                            @input=${(e: Event) => {
                                this._text = (e.target as HTMLTextAreaElement).value;
                                this._error = undefined;
                            }}
                        ></uui-textarea>
                        <div class="counter ${this.#overLimit ? "over" : ""}">${length} / ${UAI_MEMORY_MAX_LENGTH}</div>
                        ${this._error ? html`<div class="error" role="alert">${this._error}</div>` : nothing}
                    </div>
                </umb-property-layout>
                <umb-property-layout
                    orientation="vertical"
                    label=${this.localize.term("uaiMemory_forgetAfter")}
                    description=${this.localize.term("uaiMemory_forgetAfterDescription")}
                >
                    <uui-input
                        slot="editor"
                        id="expires"
                        type="date"
                        label=${this.localize.term("uaiMemory_forgetAfter")}
                        .value=${this._expiresOn}
                        @input=${(e: Event) => (this._expiresOn = (e.target as HTMLInputElement).value)}
                    ></uui-input>
                </umb-property-layout>
                <uui-button
                    slot="actions"
                    label=${this.localize.term("general_cancel")}
                    @click=${() => this.modalContext?.reject()}
                ></uui-button>
                <uui-button
                    slot="actions"
                    look="primary"
                    color="positive"
                    .state=${this._saving ? "waiting" : undefined}
                    label=${this.localize.term("buttons_save")}
                    ?disabled=${!this.#canSave}
                    @click=${() => this.#save()}
                ></uui-button>
            </uui-dialog-layout>
        `;
    }

    static override styles = [
        css`
            uui-dialog-layout {
                min-width: 400px;
            }
            /* Reads as a subtitle: pulled up under the headline, like a description under its label. */
            .saved-by {
                margin: calc(-1 * var(--uui-size-space-5)) 0 0;
                color: var(--uui-color-text-alt);
            }
            uui-input {
                width: 100%;
            }
            /* Red border without uui's own "error" state, which adds a second "This field is invalid" line. */
            uui-textarea.invalid {
                --uui-textarea-border-color: var(--uui-color-danger);
            }
            umb-property-layout {
                padding: var(--uui-size-space-5) 0;
                border-bottom: 1px solid var(--uui-color-divider-standalone);
            }
            .editor {
                display: flex;
                flex-direction: column;
                gap: var(--uui-size-space-1);
            }
            .counter {
                color: var(--uui-color-text-alt);
            }
            .counter.over,
            .error {
                color: var(--uui-color-danger);
            }
            .error {
                font-size: var(--uui-type-small-size);
            }
        `,
    ];
}

declare global {
    interface HTMLElementTagNameMap {
        "uai-edit-memory-modal": UaiEditMemoryModalElement;
    }
}

export default UaiEditMemoryModalElement;
